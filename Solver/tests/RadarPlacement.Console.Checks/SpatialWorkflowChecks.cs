using System.Text.Json;
using static ConsoleFixtures;

internal static class SpatialWorkflowChecks
{
    /// <summary>Проводит 2D и 3D через общий диалог, просмотр и повторный экспорт с картами.</summary>
    internal static void Mixed()
    {
        using var h = new Harness(Lines("8", "10", "4", "", "5", "", "6", "2", "3", "", "0", "0"));
        Require(h.Run() == 0, "Не завершился диалог.");
        var entries = h.App.Session.Scenes;
        Require(entries.Count == 2 && entries[0].Result is not null && entries[1].SpatialResult is not null &&
            entries.All(e => e.HasResult && e.UsesSettings(h.App.Session.Settings)), "Смешанная серия не рассчитана.");
        var files = Results(h.App.Session.OutputDirectory);
        Require(files.Length == 4, "Не сохранены обе сцены дважды.");
        int grids = 0;
        foreach (string file in files)
        {
            using var json = JsonDocument.Parse(File.ReadAllText(file));
            var root = json.RootElement;
            if (root.GetProperty("solver").TryGetProperty("coverageGrid", out _)) grids++;
            if (root.GetProperty("mode").GetString() != "3D") continue;
            Require(root.GetProperty("radars").EnumerateArray().All(r => r.GetProperty("position").TryGetProperty("z", out _)),
                "Нет высоты в экспорте.");
            Require(root.GetProperty("solver").GetProperty("totalTowerCost").GetDecimal() ==
                entries[1].SpatialResult!.TotalTowerCost, "Цена в файле расходится с расчётом.");
        }
        Require(grids == 2 && h.Text.Contains("Итоговая стоимость вышек", StringComparison.Ordinal),
            "Нет карт или просмотра 3D.");
    }

    /// <summary>Проверяет отсутствие потолка при загрузке, расчёте, просмотре и сохранении.</summary>
    internal static void Unbounded()
    {
        using var h = new Harness(Lines("1", Path.Combine(AppContext.BaseDirectory, "Fixtures", "scene-3d-unbounded.json"),
            "4", "", "5", "", "0"));
        var settings = new RadarPlacement.Serialization.SolverSettingsJson().Load(
            Path.Combine(AppContext.BaseDirectory, "Fixtures", "solver-settings-3d.json"));
        h.App.Session.SetSettings(settings with { Spatial = settings.Spatial! with { VerticalCoverageStep = 200 } });
        h.Run();
        var entry = h.App.Session.Scenes.Single();
        Require(entry.SpatialResult?.Coverage.IsUnbounded == true && entry.SavedPath is not null,
            "Бесконечное небо не рассчитано.");
        Require(h.Text.Contains("процент покрытия не выводится", StringComparison.Ordinal), "Показан неверный процент.");
        using var json = JsonDocument.Parse(File.ReadAllText(entry.SavedPath!));
        Require(json.RootElement.GetProperty("solver").GetProperty("coverage").GetProperty("coveragePercent").ValueKind ==
            JsonValueKind.Null, "В экспорт попал конечный процент.");
    }

    /// <summary>Запускает 3D-пример в отдельном процессе консоли и проверяет готовый файл.</summary>
    internal static void Process()
    {
        using var h = new Harness("");
        var result = ProcessChecks.RunProcess(h.Root, Lines("10", "4", "", "5", "", "0"));
        Require(result.Code == 0 && result.Output.Contains("Итоговая стоимость вышек", StringComparison.Ordinal),
            "Настоящий процесс не выполнил 3D-расчёт: " + result.Output);
        Require(Results(Path.Combine(h.Root, "Result")).Length == 1, "Нет файла настоящего процесса 3D.");
    }
}
