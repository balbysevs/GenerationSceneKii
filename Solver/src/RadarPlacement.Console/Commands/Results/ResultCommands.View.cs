using RadarPlacement.Features;

namespace RadarPlacement.ConsoleApp;

internal sealed partial class ResultCommands
{
    /// <summary>Последовательно показывает выбранные сцены и их расчёты.</summary>
    internal void ViewResults()
    {
        var selected = _scenes.SelectScenes("Просмотреть");
        if (selected.Length == 0) { _ui.Pause(); return; }
        foreach (var entry in selected)
        {
            Session.CurrentScene = entry;
            _ui.BeginScreen("Сведения о сцене и результат");
            ShowScene(entry);
            _ui.Pause();
        }
    }

    /// <summary>Выводит геометрию сцены, показатели готового расчёта, координаты радаров и путь к результату.</summary>
    private void ShowScene(SceneEntry entry)
    {
        if (entry.Document.SpatialScene is not null)
        {
            ShowSpatialScene(entry);
            return;
        }
        var scene = entry.Document.Scene;
        _ui.Line();
        _ui.Line("Сцена: " + ConsoleUi.Safe(entry.Document.SceneId));
        _ui.Line("Источник: " + ConsoleUi.Safe(entry.SourcePath));
        _ui.Line($"Участок: {ConsoleUi.Number(scene.Bounds.Width)} × {ConsoleUi.Number(scene.Bounds.Height)} м; " +
            $"КИИ: {ConsoleUi.Number(scene.CriticalInfrastructure.Width)} × {ConsoleUi.Number(scene.CriticalInfrastructure.Height)} м; помех: {scene.Obstacles.Count}.");
        if (entry.LastFailure is not null) _ui.Line("Последняя неудачная попытка: " + ConsoleUi.Safe(entry.LastFailure));
        if (entry.Result is not { } result) { _ui.Line("Расчёт ещё не завершён."); return; }
        if (!entry.UsesSettings(Session.Settings))
            _ui.Line("Это ранее рассчитанный результат с другими настройками. Новые настройки к нему не применялись.");
        _ui.Line($"Радаров: {result.Radars.Count}; радиус: {ConsoleUi.Number(result.RadarSettings.Radius)} м.");
        _ui.Line($"Шаги этого расчёта: позиции {ConsoleUi.Number(result.Discretization.CandidateStep)} м, покрытие {ConsoleUi.Number(result.Discretization.CoverageStep)} м.");
        _ui.Line($"Сетка: {result.Coverage.Columns} × {result.Coverage.Rows}; кандидатов: {result.CandidatePositions.Count}.");
        _ui.Line($"Покрыто: {result.Coverage.CoveredCellCount} из {result.Coverage.ObservableCellCount} наблюдаемых ячеек; {ConsoleUi.Percentage(result.Coverage.CoveragePercent)}.");
        _ui.Line($"Площадь покрытия: {ConsoleUi.Number(result.Coverage.CoveredArea)} м²; " +
            $"наблюдаемая площадь по сетке: {ConsoleUi.Number(result.Coverage.ObservableArea)} м².");
        _ui.Line($"Глобальный максимум дискретной модели подтверждён. Узлов поиска: {result.VisitedSearchNodes}; отсечено: {result.PrunedSearchNodes}.");
        _ui.Line("Координаты радаров, метры:");
        for (int i = 0; i < result.Radars.Count; i++)
        {
            var point = result.Radars[i].Position;
            _ui.Line($"  {i + 1}. X = {point.X.ToString("G17", ConsoleUi.Russian)}; Y = {point.Y.ToString("G17", ConsoleUi.Russian)}");
        }
        _ui.Line("Файл результата: " + (entry.SavedPath is null ? "не сохранён; используйте пункт 6" : ConsoleUi.Safe(entry.SavedPath)));
    }
}
