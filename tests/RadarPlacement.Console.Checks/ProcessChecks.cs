using System.Diagnostics;
using System.Text;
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

    private static (int Code, string Output) RunProcess(string workingDirectory, string input, params string[] arguments)
    {
        // Тест запускается из bin/<Configuration>/net10.0; определяем соседнюю сборку приложения.
        string configuration = new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name;
        string repository = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));
        string app = Path.Combine(repository, "src", "RadarPlacement.Console", "bin", configuration, "net10.0", "RadarPlacement.Console.dll");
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
