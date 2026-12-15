using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using RadarPlacement.Core.Spatial;
using RadarPlacement.Serialization;
using static ConsoleFixtures;

internal static class ProcessChecks
{
    internal static void CheckRealProcess()
    {
        using var h = new Harness("");
        var help = RunProcess(h.Root, "", "--help");
        Require(help.Code == 0 && help.Output.Contains("интерактивная консоль", StringComparison.Ordinal), "Справка настоящего процесса не работает.");
        Require(RunProcess(h.Root, "", "--bad").Code == 2, "Неверный код завершения настоящего процесса.");
        var workflow = RunProcess(h.Root, Lines("8", "4", "", "5", "1", "0"));
        Require(workflow.Code == 0 && workflow.Output.Contains("Координаты радаров", StringComparison.Ordinal), "Полный диалог настоящего процесса не прошёл: " + workflow.Output);
        Require(Results(Path.Combine(h.Root, "Result")).Length == 1, "Настоящий процесс не сохранил результат.");
    }

    internal static void CheckMixedBatch()
    {
        using var h = new Harness("");
        string planar = CopyScene(h.Root, "план 2D.json");
        string spatial = Path.Combine(h.Root, "объём 3D.json");
        string invalid = Path.Combine(h.Root, "invalid.json");
        string settings = Path.Combine(h.Root, "settings.json");

        var scene = JsonNode.Parse(File.ReadAllText(planar))!;
        scene["mode"] = "3D";
        scene["bounds"]!["max"]!["z"] = 100;
        foreach (var item in scene["objects"]!.AsArray()) item!["geometry"]!["height"] = 20;
        File.WriteAllText(spatial, scene.ToJsonString());
        File.WriteAllText(invalid, "{}");

        var common = ExampleSettings();
        var json = new SolverRunSettingsJson();
        File.WriteAllText(settings, json.Serialize(new(common, new SpatialDiscretization { TowerPrice = 600_000 })));

        var result = RunProcess(h.Root, "", "--batch", settings, planar, invalid, spatial);
        Require(result.Code == 1 && result.Output.Contains("invalid.json", StringComparison.Ordinal), "Ошибка входного файла не отражена: " + result.Output);
        var files = Results(Path.Combine(h.Root, "Result")).Order().ToArray();
        Require(files.Length == 2, "Серия должна сохранить обе корректные сцены: " + result.Output);
        using var first = JsonDocument.Parse(File.ReadAllText(files[0]));
        using var second = JsonDocument.Parse(File.ReadAllText(files[1]));
        Require(first.RootElement.GetProperty("mode").GetString() == "2D" &&
            second.RootElement.GetProperty("mode").GetString() == "3D" &&
            second.RootElement.GetProperty("solver").GetProperty("settings").GetProperty("towerPrice").GetDecimal() == 600_000,
            "Результаты должны содержать исходные режимы и тариф 3D.");

        var successful = RunProcess(h.Root, "", "--batch", settings, spatial);
        Require(successful.Code == 0 && Results(Path.Combine(h.Root, "Result")).Length == 3,
            "Успешный повторный запуск должен сохранить результаты в новую папку.");
        Require(RunProcess(h.Root, "", "--batch", settings).Code == 2, "Команде пакетного расчёта нужна хотя бы одна сцена.");
    }

    private static (int Code, string Output) RunProcess(string workingDirectory, string input, params string[] arguments)
    {
        // Тест запускается из bin/<Configuration>/net8.0; определяем соседнюю сборку приложения.
        string configuration = new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name;
        string repository = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));
        string app = Path.Combine(repository, "src", "RadarPlacement.Console", "bin", configuration, "net8.0", "RadarPlacement.Console.dll");
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        start.ArgumentList.Add(app);
        foreach (string argument in arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Не удалось запустить приложение.");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        process.StandardInput.Write(input);
        process.StandardInput.Close();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try { process.WaitForExitAsync(timeout.Token).GetAwaiter().GetResult(); }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit();
            throw new InvalidOperationException("Консоль не завершилась за 30 секунд.");
        }
        return (process.ExitCode, stdout.GetAwaiter().GetResult() + stderr.GetAwaiter().GetResult());
    }
}
