using System.Text.Json.Nodes;
using RadarPlacement.ConsoleApp;
using static ConsoleFixtures;

internal static class UnifiedConsoleChecks
{
    internal static void GeneratedWorkflow()
    {
        using var h = new TestWorkspace();
        using var cancellation = new OperationCancellation();
        var terminal = new RecordingTerminal { Size = (200, 30) };
        terminal.Lines("1", "1", "1", "", "0", "0");
        var console = new SceneGenConsole(TextReader.Null, TextWriter.Null, h.Root, cancellation, terminal);
        string generatorSettings = Path.Combine(h.Root, "Input", "Generator", "settings.json");
        string generatedDirectory = Path.Combine(h.Root, "Result", "Generated");
        string solvedDirectory = Path.Combine(h.Root, "Result", "Solved");
        bool sawGenerator = false;
        bool sawSolverBeforeCalculation = false;
        terminal.OnRead = () =>
        {
            string frame = terminal.Frames[^1];
            if (!sawGenerator && frame.Contains("1 — Сгенерировать"))
            {
                Require(frame.Replace("\n", "").Contains(generatorSettings), "Генератор не показал путь к настройкам.");
                Require(Directory.Exists(Path.GetDirectoryName(generatorSettings)), "Папка генератора не создана.");
                File.WriteAllText(generatorSettings, GeneratorSettings());
                sawGenerator = true;
            }
            if (!sawSolverBeforeCalculation && frame.Contains("Выбрано сцен из генератора: 2"))
            {
                Require(Directory.GetFiles(generatedDirectory, "*.json", SearchOption.AllDirectories).Length == 2,
                    "К переходу в решатель серия должна быть сохранена.");
                Require(!Directory.Exists(solvedDirectory), "Расчёт начался без команды пользователя.");
                sawSolverBeforeCalculation = true;
            }
        };

        Require(console.RunAsync(Array.Empty<string>()).GetAwaiter().GetResult() == 0 && terminal.Remaining == 0,
            "Двухступенчатый диалог не завершён.");
        Require(sawGenerator && sawSolverBeforeCalculation, "Нет автоматического перехода в решатель.");
        var files = Results(solvedDirectory);
        Require(files.Length == 2 && files.All(path => JsonNode.Parse(File.ReadAllText(path))!["mode"]!.GetValue<string>() == "2D"),
            "Нет решений обеих сцен из текущего запуска генератора.");
        Require(terminal.Frames.Any(frame => frame.Contains("Площадь покрытия") && frame.Contains("Радар 1")), "Нет сводки 2D.");
    }

    internal static void EmptySceneDirectory()
    {
        using var h = new TestWorkspace();
        string scenes = Path.Combine(h.Root, "Input", "Solver", "Scenes");
        var workflow = ProcessChecks.RunProcess(h.Root, Lines("2", "1", "0", "0"));
        Require(workflow.Code == 0 && Directory.Exists(scenes) && workflow.Output.Contains("Добавьте JSON-сцены в " + scenes),
            "Пустая папка не обработана: " + workflow.Output);
        Require(!Directory.Exists(Path.Combine(h.Root, "Result")), "Без сцен создан результат.");
    }

    internal static void DirectSolver()
    {
        using var h = new TestWorkspace();
        string scenes = Path.Combine(h.Root, "Input", "Solver", "Scenes");
        string solved = Path.Combine(h.Root, "Result", "Solved");
        CopyScene(scenes, "своя сцена 2d.JSON");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Fixtures", "scene-3d.json"), Path.Combine(scenes, "own-3d.json"));
        File.WriteAllText(Path.Combine(scenes, "invalid.json"), "{}");
        File.WriteAllText(Path.Combine(scenes, "notes.txt"), "Файл для проверки фильтра поиска.");
        CopyScene(Path.Combine(scenes, "Archive"), "archived.json");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Fixtures", "solver-settings-3d.json"),
            Path.Combine(h.Root, "Input", "Solver", "solver-settings.json"));
        var workflow = ProcessChecks.RunProcess(h.Root, Lines("2", "", "0", "0"));
        Require(workflow.Code == 0 && !Directory.Exists(solved), "Пустая команда запустила решение.");

        workflow = ProcessChecks.RunProcess(h.Root, Lines("2", "1", "0", "0"));
        Require(workflow.Code == 0 && Results(solved).Length == 2, "Не получены решения своих сцен: " + workflow.Output);
        Require(workflow.Output.Contains(scenes) && workflow.Output.Contains("своя сцена 2d.JSON") &&
            workflow.Output.Contains("Настройки загружены") &&
            workflow.Output.Contains("Площадь покрытия") && workflow.Output.Contains("Объём покрытия") &&
            workflow.Output.Contains("Итоговая стоимость вышек") && workflow.Output.Contains("Время расчёта") &&
            workflow.Output.Contains("Сохранено результатов: 2 из 3"),
            "В выводе отсутствуют путь или характеристики решений: " + workflow.Output);
    }

    private static string GeneratorSettings() =>
        "{\"mode\":\"2D\",\"sceneSize\":{\"length\":10000,\"width\":10000,\"height\":0}," +
        "\"kiiSize\":{\"length\":100,\"width\":100,\"height\":0},\"obstacleSizes\":{" +
        "\"length\":{\"min\":20,\"max\":50},\"width\":{\"min\":20,\"max\":50},\"height\":{\"min\":0,\"max\":0}}," +
        "\"obstacleCount\":0,\"distanceToNearestObstacle\":500,\"minDistanceBetweenObstacles\":30,\"sceneCount\":2,\"seed\":12345}";
}
