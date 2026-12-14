using System.Diagnostics;
using RadarPlacement.Core;
using RadarPlacement.Features;
using RadarPlacement.Serialization;

namespace RadarPlacement.ConsoleApp;

internal static class BatchPlacement
{
    /// <summary>Читает общие настройки, рассчитывает каждую сцену и сохраняет успешные результаты в отдельной папке серии.</summary>
    internal static async Task<int> RunAsync(string[] args, OperationCancellation cancellation)
    {
        if (args.Length < 2)
        {
            System.Console.Error.WriteLine("Использование: --batch настройки.json сцена1.json [сцена2.json ...]");
            return 2;
        }

        using var operation = cancellation.Begin();
        var token = operation.Token;
        try
        {
            var settings = await new SolverSettingsJson().LoadAsync(args[0], cancellationToken: token);
            string directory = Path.GetFullPath(Path.Combine("Result", $"run-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}"));
            string[] scenes = args[1..];
            int saved = await CalculateAsync(scenes, settings, directory, System.Console.WriteLine, System.Console.Error.WriteLine, token);
            System.Console.WriteLine($"Сохранено результатов: {saved} из {scenes.Length}.");
            return saved == scenes.Length ? 0 : 1;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            System.Console.Error.WriteLine("Пакетный расчёт отменён. Готовые результаты сохранены.");
            return 130;
        }
        catch (Exception error) when (IsInputError(error))
        {
            System.Console.Error.WriteLine($"Ошибка пакетного расчёта: {ConsoleUi.Safe(error.Message)}");
            return 1;
        }
    }

    /// <summary>Рассчитывает серию, сохраняет готовые файлы и сообщает об ошибках отдельных сцен.</summary>
    internal static async Task<int> CalculateAsync(IReadOnlyList<string> scenes, SolverSettings2D settings, string directory,
        Action<string> write, Action<string> writeError, CancellationToken token,
        Action<SceneFilePlacement, TimeSpan>? showDetails = null)
    {
        var solver = new SceneFileSolver(new PlacementSolver(new RadarPlacementSolver2D(), new RadarPlacementSolver3D()));
        int saved = 0;
        for (int i = 0; i < scenes.Count; i++)
        {
            token.ThrowIfCancellationRequested();
            string scenePath = scenes[i];
            try
            {
                string json = await SceneFileSolver.ReadInputAsync(scenePath, token);
                var stopwatch = Stopwatch.StartNew();
                var placement = solver.Calculate(json, settings, token: token);
                stopwatch.Stop();
                string output = Path.Combine(directory, $"scene-{i + 1:D6}.solved.json");
                await placement.SaveAsync(output, token: token);
                saved++;
                write($"{ConsoleUi.Safe(Path.GetFileName(scenePath))} → {ConsoleUi.Safe(output)}");
                showDetails?.Invoke(placement, stopwatch.Elapsed);
            }
            catch (Exception error) when (IsInputError(error))
            {
                writeError($"{ConsoleUi.Safe(scenePath)}: {ConsoleUi.Safe(error.Message)}");
            }
        }
        return saved;
    }

    private static bool IsInputError(Exception error) =>
        ConsoleErrors.IsExpected(error) || error is InvalidOperationException;
}
