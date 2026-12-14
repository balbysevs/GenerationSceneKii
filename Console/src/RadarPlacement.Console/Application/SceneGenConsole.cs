using RadarPlacement.Serialization;
using SceneGenerator.Core.Generation;
using SceneGenerator.Serialization;

namespace RadarPlacement.ConsoleApp;

internal sealed class SceneGenConsole
{
    private readonly ConsoleUi _ui;
    private readonly OperationCancellation _cancellation;
    private readonly string _generatorSettings;
    private readonly string _solverSettings;
    private readonly string _solverScenes;
    private readonly string _generatedResults;
    private readonly string _solvedResults;

    internal SceneGenConsole(TextReader input, TextWriter output, string workingDirectory,
        OperationCancellation cancellation, IConsoleTerminal? terminal = null)
    {
        string root = Path.GetFullPath(workingDirectory);
        _ui = new ConsoleUi(input, output, terminal);
        _cancellation = cancellation;
        _generatorSettings = Path.Combine(root, "Input", "Generator", "settings.json");
        _solverSettings = Path.Combine(root, "Input", "Solver", "solver-settings.json");
        _solverScenes = Path.Combine(root, "Input", "Solver", "Scenes");
        _generatedResults = Path.Combine(root, "Result", "Generated");
        _solvedResults = Path.Combine(root, "Result", "Solved");
    }

    internal async Task<int> RunAsync(string[] args)
    {
        if (args.Length == 1 && args[0] is "--help" or "-h" or "/?")
        {
            _ui.Line("SceneGen — интерактивная консоль для генерации и решения сцен.");
            _ui.Line("Запустите без аргументов. После генерации откроется экран решателя.");
            ShowGeneratorPaths();
            ShowSolverPaths();
            _ui.Line("--batch настройки.json сцена1.json [сцена2.json ...] — расчёт серии из скрипта.");
            return 0;
        }
        if (args.Length != 0)
        {
            _ui.Line("Неизвестные аргументы. Запустите без аргументов для меню или с --help для справки.");
            return 2;
        }

        try
        {
            while (true)
            {
                _ui.BeginScreen("SceneGen");
                _ui.Line("1 — Генератор");
                _ui.Line("2 — Решатель для своих сцен");
                _ui.Line("0 — Выход");
                switch (_ui.Read("Выберите пункт: "))
                {
                    case "1":
                        var generated = RunGenerator();
                        if (generated is not null) await RunSolverAsync(generated);
                        break;
                    case "2": await RunSolverAsync(); break;
                    case "0": return 0;
                    default: ShowInvalidChoice(); break;
                }
            }
        }
        catch (EndOfInputException)
        {
            return 0;
        }
    }

    private List<string>? RunGenerator()
    {
        while (true)
        {
            _ui.BeginScreen("Генератор");
            ShowGeneratorPaths();
            PrepareDirectory(Path.GetDirectoryName(_generatorSettings)!);
            _ui.Line("1 — Сгенерировать");
            _ui.Line("0 — Назад");
            string choice = _ui.Read("Выберите действие: ");
            if (choice == "0") return null;
            if (choice != "1") { ShowInvalidChoice(); continue; }

            var generated = GenerateScenes();
            if (generated is not null) return generated;
            _ui.Pause();
        }
    }

    private List<string>? GenerateScenes()
    {
        _ui.BeginScreen("Генерация сцен");
        using var operation = _cancellation.Begin();
        string directory = NewRunDirectory(_generatedResults);
        var files = new List<string>();
        try
        {
            var settings = new JsonGenerationSettingsReader().Read(_generatorSettings);
            var source = new GeneratedSceneSource(settings);
            foreach (var (_, path) in GeneratedSceneExport.Write(source, directory, operation.Token))
            {
                files.Add(path);
                _ui.Progress($"Сохранено сцен: {files.Count} из {settings.SceneCount}");
            }
            return files;
        }
        catch (OperationCanceledException) when (operation.Token.IsCancellationRequested)
        {
            _ui.Line("Генерация отменена.");
        }
        catch (Exception error) when (ConsoleErrors.IsExpected(error) || error is InvalidOperationException)
        {
            _ui.Line("Ошибка генерации: " + ConsoleUi.Safe(error.Message));
        }
        if (files.Count > 0) _ui.Line($"Сохранено сцен: {files.Count}. Папка: {ConsoleUi.Safe(directory)}");
        return null;
    }

    private async Task RunSolverAsync(IReadOnlyList<string>? generated = null)
    {
        while (true)
        {
            _ui.BeginScreen("Решатель");
            ShowSolverPaths();
            PrepareDirectory(_solverScenes);
            if (generated is { Count: > 0 })
            {
                _ui.Line($"Выбрано сцен из генератора: {generated.Count}");
                _ui.Line(ConsoleUi.Safe(Path.GetDirectoryName(generated[0])!));
            }
            _ui.Line("1 — Рассчитать");
            _ui.Line("0 — Назад");
            string choice = _ui.Read("Выберите действие: ");
            if (choice == "0") return;
            if (choice != "1") { ShowInvalidChoice(); continue; }

            _ui.BeginScreen("Расчёт сцен");
            await SolveAsync(generated);
            _ui.Pause();
        }
    }

    private async Task SolveAsync(IReadOnlyList<string>? generated)
    {
        using var operation = _cancellation.Begin();
        try
        {
            IReadOnlyList<string> scenes = generated ?? Directory.EnumerateFiles(_solverScenes)
                .Where(path => Path.GetExtension(path).Equals(".json", StringComparison.OrdinalIgnoreCase))
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (scenes.Count == 0)
            {
                _ui.Line("Добавьте JSON-сцены в " + ConsoleUi.Safe(_solverScenes));
                return;
            }

            var settings = await ReadSolverSettingsAsync(operation.Token);
            string directory = NewRunDirectory(_solvedResults);
            Directory.CreateDirectory(directory);
            _ui.Line("Результаты расчёта: " + ConsoleUi.Safe(directory));
            int saved = await BatchPlacement.CalculateAsync(scenes, settings, directory, _ui.Line, _ui.Line,
                operation.Token, (placement, elapsed) => PlacementSummary.Show(_ui, placement, elapsed));
            _ui.Line($"Сохранено результатов: {saved} из {scenes.Count}.");
        }
        catch (OperationCanceledException) when (operation.Token.IsCancellationRequested)
        {
            _ui.Line("Расчёт отменён. Готовые файлы сохранены.");
        }
        catch (Exception error) when (ConsoleErrors.IsExpected(error))
        {
            _ui.Line("Ошибка расчёта: " + ConsoleUi.Safe(error.Message));
        }
    }

    private async Task<SolverSettings2D> ReadSolverSettingsAsync(CancellationToken token)
    {
        try
        {
            var settings = await new SolverSettingsJson().LoadAsync(_solverSettings, cancellationToken: token);
            _ui.Line("Настройки загружены из " + ConsoleUi.Safe(_solverSettings));
            return settings;
        }
        catch (FileNotFoundException)
        {
            _ui.Line("Используются стандартные настройки решателя.");
            return new SolverSettings2D();
        }
    }

    private void ShowGeneratorPaths()
    {
        _ui.Line("Файл настроек генератора: " + ConsoleUi.Safe(_generatorSettings));
        _ui.Line("Пример настроек: " + ConsoleUi.Safe(Path.Combine(AppContext.BaseDirectory, "Demo", "generator-settings.json")));
        _ui.Line("Готовые сцены: " + ConsoleUi.Safe(_generatedResults));
    }

    private void ShowSolverPaths()
    {
        _ui.Line("Папка для своих JSON-сцен: " + ConsoleUi.Safe(_solverScenes));
        _ui.Line("Файл своих настроек (по желанию): " + ConsoleUi.Safe(_solverSettings));
        _ui.Line("Готовые решения: " + ConsoleUi.Safe(_solvedResults));
    }

    private void PrepareDirectory(string path)
    {
        try { Directory.CreateDirectory(path); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            _ui.Line("Не удалось подготовить папку: " + ConsoleUi.Safe(error.Message));
        }
    }

    private void ShowInvalidChoice()
    {
        _ui.Line("Выберите один из показанных пунктов.");
        _ui.Pause();
    }

    private static string NewRunDirectory(string root) => Path.Combine(root, $"run-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}");
}
