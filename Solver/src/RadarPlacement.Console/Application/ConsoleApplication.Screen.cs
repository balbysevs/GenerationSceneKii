using RadarPlacement.Features;
namespace RadarPlacement.ConsoleApp;

internal sealed partial class ConsoleApplication
{
    /// <summary>
    /// Строит общую для всех экранов панель из актуального состояния сеанса.
    /// Текущая сцена меняется при загрузке, выборе, просмотре и переходе к следующей
    /// сцене серии. Параметры панели относятся к следующему запуску; старый результат
    /// явно отмечается, если он был рассчитан с другими параметрами.
    /// </summary>
    private IReadOnlyList<string> BuildHeader()
    {
        var settings = Session.Settings;
        var entry = Session.CurrentScene;
        int ready = Session.Scenes.Count(s => s.UsesSettings(settings));
        int unsaved = Session.Scenes.Count(s => s.HasResult && s.SavedPath is null);
        string scene = entry is null ? "Сцена: не выбрана" :
            $"Сцена #{Session.GetSceneNumber(entry)} | ID: {entry.Document.SceneId}";
        string geometry = entry is null ? "Загрузите JSON: пункт 1, 2 или 8." :
            $"Участок {ConsoleUi.Number(entry.Document.Bounds.Width)} × {ConsoleUi.Number(entry.Document.Bounds.Height)} м | " +
            $"Помех: {entry.Document.ObstacleCount}";
        string coverage = entry?.SpatialResult?.Coverage.IsUnbounded == true
            ? $"{ConsoleUi.Number(entry.SpatialResult.Coverage.CoveredVolume)} м³; небо не ограничено"
            : ConsoleUi.Percentage(entry?.CoveragePercent);
        string result = entry is null || !entry.HasResult ? "Результат: нет" :
            $"Результат: {coverage} | " +
            (entry.UsesSettings(settings) ? "актуален" : "ДРУГИЕ НАСТРОЙКИ") + " | " +
            (entry.SavedPath is null ? "НЕ СОХРАНЁН" : "сохранён");
        if (entry?.LastFailure is not null) result += " | последняя попытка: сбой/отмена";
        return new[]
        {
            $"RadarPlacement | {entry?.Document.Mode ?? "2D/3D"} | Сцен: {Session.Scenes.Count} | Готово: {ready} | Не сохранено: {unsaved}",
            scene,
            $"Радары: {settings.Radars.RadarCount} | Радиус: {ConsoleUi.Number(settings.Radars.Radius)} м",
            $"Шаг позиций: {ConsoleUi.Number(settings.Discretization.CandidateStep)} м | Покрытия: {ConsoleUi.Number(settings.Discretization.CoverageStep)} м",
            result,
            geometry,
            "Вывод: " + Session.OutputDirectory,
            "Карты покрытия в JSON: " + (Session.IncludeCoverageGrid ? "включены" : "выключены")
        };
    }
}
