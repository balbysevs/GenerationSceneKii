using RadarPlacement.Core;
using RadarPlacement.Core.Configuration;
using static CoreFixtures;

internal static class LimitChecks
{
    /// <summary>Проверяет отказ ядра при недопустимых параметрах радаров и дискретизации.</summary>
    internal static void CheckSettingsValidation()
    {
        var solver = new RadarPlacementSolver2D();
        foreach (int count in new[] { 0, -1, 11 })
            Throws<ArgumentOutOfRangeException>(() => solver.Solve(Example(), new() { RadarCount = count }));
        foreach (double radius in new[] { 0, -1, double.NaN, double.PositiveInfinity })
            Throws<ArgumentOutOfRangeException>(() => solver.Solve(Example(), new() { Radius = radius }));
        foreach (var settings in new[] {
            new DiscretizationSettings2D { CandidateStep = 0 }, new() { CoverageStep = double.NaN },
            new() { MaxCandidatePositions = 0 }, new() { MaxGridCells = 0 }, new() { MaxBitsetBytes = 0 } })
            Throws<ArgumentOutOfRangeException>(() => solver.Solve(Example(), new(), settings));
    }

    /// <summary>Проверяет лимиты кандидатов, ячеек и памяти, включая чрезвычайно малый шаг.</summary>
    internal static void CheckLimits()
    {
        var solver = new RadarPlacementSolver2D();
        foreach (var settings in new[] {
            new DiscretizationSettings2D { MaxCandidatePositions = 4 },
            new() { CoverageStep = 1, MaxGridCells = 50 },
            new() { CoverageStep = 1, MaxBitsetBytes = 1 },
            new() { CandidateStep = double.Epsilon }, new() { CoverageStep = double.Epsilon } })
            Throws<DiscretizationLimitExceededException>(() => solver.Solve(Example(), new(), settings));
    }
}
