using System.Diagnostics;
using System.Text;
using static ConsoleFixtures;

internal static class ProcessChecks
{
    /// <summary>Проверяет справку и коды возврата собранной консоли.</summary>
    internal static void CheckArguments()
    {
        using var h = new TestWorkspace();
        var help = RunProcess(h.Root, "", "--help");
        Require(help.Code == 0 && help.Output.Contains("интерактивная консоль", StringComparison.Ordinal), "Справка настоящего процесса не работает.");
        Require(RunProcess(h.Root, "", "--bad").Code == 2, "Неверный код завершения настоящего процесса.");
        Require(!help.Output.Contains("--legacy-menu") && RunProcess(h.Root, "", "--legacy-menu").Code == 2,
            "Удалённое меню осталось доступно.");
    }

    internal static void CheckBatch()
    {
        using var h = new TestWorkspace();
        CopyScene(h.Root);
        string settings = Path.Combine(AppContext.BaseDirectory, "Fixtures", "solver-settings-2d.json");
        var result = RunProcess(h.Root, "", "--batch", settings, "scene.json");
        Require(result.Code == 0 && Results(Path.Combine(h.Root, "Result")).Length == 1,
            "Не получен результат пакетного запуска: " + result.Output);
    }

    /// <summary>Передаёт процессу аргументы и стандартный ввод, собирает вывод и код завершения с ограничением времени.</summary>
    internal static (int Code, string Output) RunProcess(string workingDirectory, string input, params string[] arguments)
    {
        // Тест запускается из bin/<Configuration>/<Framework>; определяем соседнюю сборку приложения.
        var target = new DirectoryInfo(AppContext.BaseDirectory);
        string configuration = target.Parent!.Name;
        string repository = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));
        string app = Path.Combine(repository, "src", "RadarPlacement.Console", "bin", configuration, target.Name, "RadarPlacement.Console.dll");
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
