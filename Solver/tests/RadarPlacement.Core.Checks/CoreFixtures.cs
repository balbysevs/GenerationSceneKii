using RadarPlacement.Core;
using RadarPlacement.Core.Geometry;
using RadarPlacement.Core.Models;
using RadarPlacement.Core.Results;

internal static class CoreFixtures
{
    /// <summary>Создаёт прямоугольник по минимальным и максимальным координатам для проверок ядра.</summary>
    internal static Rectangle2D R(double x1, double y1, double x2, double y2) => new(x1, y1, x2, y2);

    /// <summary>Создаёт учебную сцену с одним КИИ и одной помехой.</summary>
    internal static Scene2D Example() => new(R(0, 0, 10, 10), R(2, 2, 4, 4), new[] { R(5, 2, 6, 4) });

    /// <summary>Запускает ядро с параметрами небольших тестовых сцен.</summary>
    internal static RadarPlacementResult2D Solve(Scene2D scene, int count = 2, double radius = 4,
        double candidateStep = 2, double coverageStep = 1) => new RadarPlacementSolver2D().Solve(
            scene, new() { RadarCount = count, Radius = radius },
            new() { CandidateStep = candidateStep, CoverageStep = coverageStep });

    /// <summary>Завершает проверку с заданным сообщением, если условие ложно.</summary>
    internal static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    /// <summary>Сверяет вещественные значения с заданной абсолютной погрешностью.</summary>
    internal static void Near(double actual, double expected, double tolerance = 1e-9) =>
        Require(Math.Abs(actual - expected) <= tolerance, $"Ожидалось {expected}, получено {actual}.");

    /// <summary>Проверяет, что действие завершается исключением ожидаемого типа.</summary>
    internal static void Throws<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException($"Ожидалось исключение {typeof(T).Name}.");
    }
}
