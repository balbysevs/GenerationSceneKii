using System.Text.Json;
using System.Text.Json.Nodes;
using static ConsoleFixtures;

internal static class ResultChecks
{
    /// <summary>Проверяет продолжение серии после сбоя расчёта одной сцены.</summary>
    internal static void CheckBatchFailure()
    {
        using var h = new Harness(root =>
        {
            var large = JsonNode.Parse(File.ReadAllText(FixturePath()))!;
            large["bounds"]!["max"]!["x"] = 20000;
            large["bounds"]!["max"]!["y"] = 20000;
            File.WriteAllText(Path.Combine(root, "large.json"), large.ToJsonString());
            CopyScene(root, "normal.json");
            return Lines("1", "large.json", "1", "normal.json", "4", "", "0");
        });
        h.App.Session.SetSettings(ExampleSettings() with { Discretization = ExampleSettings().Discretization with { MaxGridCells = 150 } });
        h.Run();
        Require(h.App.Session.Scenes[0].Result is null && h.App.Session.Scenes[1].Result is not null, "Ошибка первой сцены не должна мешать второй.");
        Require(Results(h.App.Session.OutputDirectory).Length == 1 && h.Text.Contains("ошибок 1", StringComparison.Ordinal), "Неверная сводка серии.");
    }

    /// <summary>Проверяет раздельное сохранение сцен с одинаковыми именами исходных файлов.</summary>
    internal static void CheckDuplicateNames()
    {
        using var h = new Harness(root => Lines("1", CopyScene(Path.Combine(root, "one")), "1", CopyScene(Path.Combine(root, "two")), "4", "", "0"));
        h.App.Session.SetSettings(ExampleSettings());
        h.Run();
        var files = Results(h.App.Session.OutputDirectory);
        Require(files.Length == 2 && files.Select(Path.GetFileName).Distinct().Count() == 2, "Одинаковые исходные имена должны получить разные выходные файлы.");
    }

    /// <summary>Проверяет доступность прежнего результата и его параметров после неудачного пересчёта.</summary>
    internal static void CheckOldResults()
    {
        using var h = new Harness(Lines("8", "4", "", "3", "5", "4", "", "", "0", "4", "", "5", "1", "0"));
        h.Run();
        var entry = h.App.Session.Scenes.Single();
        Require(entry.Result is not null && entry.Result.Discretization.MaxCandidatePositions == 10000, "Неудачный пересчёт уничтожил прежний результат.");
        Require(entry.SavedPath is not null && File.Exists(entry.SavedPath) && !entry.UsesSettings(h.App.Session.Settings), "Прежний результат должен оставаться сохранённым и отмеченным как устаревший.");
        Require(h.Text.Contains("ранее рассчитанный результат с другими настройками", StringComparison.Ordinal), "Старый результат нельзя выдавать за новый.");
    }

    /// <summary>Проверяет добавление карт покрытия при повторном экспорте готового результата.</summary>
    internal static void CheckCoverageExport()
    {
        using var h = new Harness(Lines("8", "4", "", "6", "2", "3", "", "0", "0"));
        h.Run();
        var files = Results(h.App.Session.OutputDirectory);
        Require(files.Length == 2, "Повторный экспорт должен создавать новый файл.");
        int withGrid = files.Count(path =>
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            return doc.RootElement.GetProperty("solver").TryGetProperty("coverageGrid", out _);
        });
        Require(withGrid == 1, "Карты должны добавиться только при повторном экспорте.");
    }
}
