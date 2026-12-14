using RadarPlacement.Features;

namespace RadarPlacement.ConsoleApp;

internal sealed partial class ResultCommands
{
    /// <summary>Выводит пространственную геометрию, объём покрытия, Z, высоты и цены всех вышек.</summary>
    private void ShowSpatialScene(SceneEntry entry)
    {
        var scene = entry.Document.SpatialScene!;
        _ui.Line("Сцена 3D: " + ConsoleUi.Safe(entry.Document.SceneId));
        _ui.Line("Источник: " + ConsoleUi.Safe(entry.SourcePath));
        _ui.Line($"Участок: {ConsoleUi.Number(scene.Bounds.Width)} × {ConsoleUi.Number(scene.Bounds.Height)} м; " +
            $"земля Z = {ConsoleUi.Number(scene.GroundElevation)} м; помех: {scene.Obstacles.Count}.");
        _ui.Line(scene.UpperElevation is double top
            ? $"Верхняя граница Z = {ConsoleUi.Number(top)} м."
            : "Высота сцены бесконечна.");
        if (entry.LastFailure is not null) _ui.Line("Последняя ошибка: " + ConsoleUi.Safe(entry.LastFailure));
        if (entry.SpatialResult is not { } result) { _ui.Line("Расчёт ещё не завершён."); return; }
        if (!entry.UsesSettings(Session.Settings)) _ui.Line("Результат рассчитан с другими настройками.");
        var map = result.Coverage;
        _ui.Line($"Сетка: {map.Columns} × {map.Rows} × {map.Layers}; кандидатов: {result.CandidatePositions.Count}.");
        _ui.Line($"Расчётная высота Z: {ConsoleUi.Number(map.LowerElevation)}–{ConsoleUi.Number(map.SampledUpperElevation)} м.");
        _ui.Line($"Покрыто {map.CoveredCellCount} из {map.SampledObservableCellCount} свободных центров расчётной сетки.");
        _ui.Line($"Объём покрытия: {ConsoleUi.Number(map.CoveredVolume)} м³.");
        _ui.Line(map.IsUnbounded ? "Полный наблюдаемый объём бесконечен, процент покрытия не выводится."
            : "Покрытие: " + ConsoleUi.Percentage(map.CoveragePercent));
        _ui.Line($"Радиус: {ConsoleUi.Number(result.RadarSettings.Radius)} м; шаги XY/Z: " +
            $"{ConsoleUi.Number(result.Discretization.CoverageStep)}/{ConsoleUi.Number(result.Spatial.VerticalCoverageStep)} м.");
        _ui.Line($"Оптимум дискретной модели подтверждён; посещено {result.VisitedSearchNodes}, отсечено {result.PrunedSearchNodes}.");
        for (int i = 0; i < result.Radars.Count; i++)
        {
            var radar = result.Radars[i];
            _ui.Line($"  {i + 1}. X={radar.Position.X:G17}; Y={radar.Position.Y:G17}; Z={radar.Position.Z:G17}; " +
                $"вышка={radar.TowerHeight:G17} м; стоимость={radar.TowerCost:N2} ₽.");
        }
        _ui.Line($"Итоговая стоимость вышек: {result.TotalTowerCost:N2} ₽.");
        _ui.Line("Файл результата: " + (entry.SavedPath is null ? "не сохранён" : ConsoleUi.Safe(entry.SavedPath)));
    }
}
