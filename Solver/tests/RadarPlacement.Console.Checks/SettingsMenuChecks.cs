using RadarPlacement.Serialization;
using static ConsoleFixtures;

internal static class SettingsMenuChecks
{
    /// <summary>Проверяет редактирование параметров, граничные значения и ввод с десятичной запятой.</summary>
    internal static void CheckSettingsEditing()
    {
        using var h = new Harness(Lines("3", "1", "11", "3", "2", "2999", "3500,5", "3", "0", "250,25", "4", "500", "7", "", "0", "0"));
        h.Run();
        var settings = new SolverSettingsJson().Load(Path.Combine(h.Root, "solver-settings.json"));
        Require(settings.Radars.RadarCount == 3 && settings.Radars.Radius == 3500.5, "Потеряны параметры радаров.");
        Require(settings.Discretization.CandidateStep == 250.25 && settings.Discretization.CoverageStep == 500, "Неверные шаги.");
        Require(h.Text.Contains("положительное конечное число", StringComparison.Ordinal), "Нет понятной ошибки нулевого шага.");
    }

    /// <summary>Проверяет сохранение действующих настроек при неудачной загрузке файла.</summary>
    internal static void CheckInvalidSettingsLoad()
    {
        using var h = new Harness(root =>
        {
            File.WriteAllText(Path.Combine(root, "bad-settings.json"), "{\"radius\":5}");
            return Lines("8", "3", "6", "bad-settings.json", "0", "0");
        });
        h.Run();
        Require(h.App.Session.Settings == ExampleSettings(), "Ошибка загрузки не должна менять настройки.");
    }

    /// <summary>Проверяет запрос подтверждения при записи поверх существующего файла настроек.</summary>
    internal static void CheckSettingsOverwrite()
    {
        using var h = new Harness(root =>
        {
            new SolverSettingsJson().Save(new(), Path.Combine(root, "settings.json"));
            return Lines("8", "3", "7", "settings.json", "", "7", "settings.json", "да", "0", "0");
        });
        int confirmations = 0;
        h.Output.OnWrite = text =>
        {
            if (text.Contains("Заменить существующий файл", StringComparison.Ordinal))
            {
                confirmations++;
                Require(new SolverSettingsJson().Load(Path.Combine(h.Root, "settings.json")).Radars.RadarCount == 1,
                    "Отказ в первом диалоге должен оставить файл неизменным до второго подтверждения.");
            }
        };
        h.Run();
        Require(confirmations == 2 && new SolverSettingsJson().Load(Path.Combine(h.Root, "settings.json")) == ExampleSettings(), "Явная замена не выполнена.");
    }
}
