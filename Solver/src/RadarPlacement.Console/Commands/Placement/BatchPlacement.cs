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
            var solver = new SceneFileSolver(new PlacementSolver(new RadarPlacementSolver2D(), new RadarPlacementSolver3D()));
            string directory = Path.GetFullPath(Path.Combine("Result", $"run-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}"));
            int saved = 0;
            for (int i = 1; i < args.Length; i++)
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    string json = await SceneFileSolver.ReadInputAsync(args[i], token);
                    var placement = solver.Calculate(json, settings, token: token);
                    string output = Path.Combine(directory, $"scene-{i:D6}.solved.json");
                    await placement.SaveAsync(output, token: token);
                    System.Console.WriteLine($"{ConsoleUi.Safe(Path.GetFileName(args[i]))} → {ConsoleUi.Safe(output)}");
                    saved++;
                }
                catch (Exception error) when (IsInputError(error))
                {
                    System.Console.Error.WriteLine($"{ConsoleUi.Safe(args[i])}: {ConsoleUi.Safe(error.Message)}");
                }
            }

            System.Console.WriteLine($"Сохранено результатов: {saved} из {args.Length - 1}.");
            return saved == args.Length - 1 ? 0 : 1;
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

    private static bool IsInputError(Exception error) =>
        error is IOException or UnauthorizedAccessException or FormatException or ArgumentException or InvalidOperationException;
}
