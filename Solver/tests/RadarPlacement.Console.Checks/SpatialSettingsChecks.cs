using RadarPlacement.Serialization;
using static ConsoleFixtures;

internal static class SpatialSettingsChecks
{
    /// <summary>Проверяет редактирование шагов и цены, запись JSON и сохранение старого результата после сбоя.</summary>
    internal static void EditAndRecover()
    {
        using var h = new Harness(Lines("10", "4", "", "3", "9", "5", "7", "123456,78",
            "7", "spatial-settings.json", "5", "4", "", "", "0", "4", "", "5", "", "0"));
        h.Run();
        var settings = new SolverSettingsJson().Load(Path.Combine(h.Root, "spatial-settings.json"));
        Require(settings.Spatial is { VerticalCoverageStep: 5, TowerHeightStep: 7, TowerCostAt30Meters: 123456.78m },
            "Не сохранены параметры 3D.");
        var entry = h.App.Session.Scenes.Single();
        Require(entry.HasResult && entry.SavedPath is not null && !entry.UsesSettings(h.App.Session.Settings) &&
            entry.SpatialResult!.Spatial.VerticalCoverageStep == 10, "Сбой пересчёта заменил старый результат.");
        Require(h.Text.Contains("Результат рассчитан с другими настройками", StringComparison.Ordinal),
            "Не показан статус старого расчёта.");
    }

    /// <summary>Проверяет, что конец ввода во время настройки не применяет часть параметров.</summary>
    internal static void AtomicEditing()
    {
        using var h = new Harness(Lines("3", "9", "0", "5", "7"));
        h.Run();
        Require(h.App.Session.Settings.Spatial is null, "Применены незавершённые настройки.");
        Require(h.Text.Contains("Введите положительное конечное число", StringComparison.Ordinal), "Нулевой шаг не отклонён.");
    }
}
