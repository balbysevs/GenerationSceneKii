using System.Text.Json;
using static ConsoleFixtures;

internal static class NavigationChecks
{
    /// <summary>Проверяет справку и код завершения при неизвестных аргументах.</summary>
    internal static void CheckArguments()
    {
        using var help = new Harness("");
        Require(help.Run("--help") == 0 && help.Text.Contains("Ctrl+C", StringComparison.Ordinal), "Нет справки.");
        Require(help.App.Session.Scenes.Count == 0 && !Directory.Exists(help.App.Session.OutputDirectory), "Справка не должна менять состояние.");
        using var bad = new Harness("");
        Require(bad.Run("--unknown") == 2 && bad.Text.Contains("Неизвестные аргументы", StringComparison.Ordinal), "Неверный код аргументов.");
    }

    /// <summary>Проверяет реакцию на неверный пункт меню и конец ввода во время редактирования лимитов.</summary>
    internal static void CheckNavigation()
    {
        using var h = new Harness(Lines("abc", "42", "3", "5", "123"));
        Require(h.Run() == 0 && h.Text.Contains("Ввод завершён", StringComparison.Ordinal), "EOF должен завершать диалог.");
        Require(h.Text.Contains("Введите номер пункта", StringComparison.Ordinal), "Неверный пункт должен объясняться.");
        Require(h.App.Session.Settings.Discretization.MaxCandidatePositions == 10000, "Незавершённое изменение лимитов не должно применяться.");
    }

    /// <summary>Проходит путь от загрузки примера до сохранения расчёта и просмотра координат.</summary>
    internal static void CheckDemoWorkflow()
    {
        using var h = new Harness(Lines("8", "4", "", "5", "1", "0"));
        Require(h.Run() == 0, "Ошибка сеанса.");
        var entry = h.App.Session.Scenes.Single();
        Require(entry.Result is not null && entry.SavedPath is not null && File.Exists(entry.SavedPath), "Нет автоматически сохранённого результата.");
        using var result = JsonDocument.Parse(File.ReadAllText(entry.SavedPath!));
        Require(result.RootElement.GetProperty("radars").GetArrayLength() == 2, "Неверное количество радаров.");
        Require(h.Text.Contains("Координаты радаров", StringComparison.Ordinal) && h.Text.Contains("Глобальный максимум", StringComparison.Ordinal), "Нет просмотра результата.");
    }
}
