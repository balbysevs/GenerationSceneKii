using RadarPlacement.Core.Geometry;
using RadarPlacement.Core.Models;
using static CoreFixtures;
using static ExhaustiveCoverage;

internal static class SolverChecks
{
    /// <summary>Сравнивает результат полного расчёта сцены с независимым перебором допустимых позиций.</summary>
    internal static void CheckSceneOptima()
    {
        var random = new Random(671);
        for (int trial = 0; trial < 24; trial++)
        {
            var obstacle = R(6, random.Next(0, 7), 7, 9);
            var scene = new Scene2D(R(0, 0, 10, 10), R(2, 2, 4, 4), new[] { obstacle });
            int count = 1 + trial % 3;
            double radius = 2 + random.NextDouble() * 5;
            var result = Solve(scene, count, radius, 1);
            var masks = new ulong[result.CandidatePositions.Count][];
            for (int candidate = 0; candidate < masks.Length; candidate++)
            {
                masks[candidate] = new ulong[2];
                for (int row = 0; row < 10; row++)
                    for (int column = 0; column < 10; column++)
                        if (Visibility2D.CanObserve(scene, result.CandidatePositions[candidate], new(column + 0.5, row + 0.5), radius))
                        {
                            int cell = row * 10 + column;
                            masks[candidate][cell / 64] |= 1UL << (cell % 64);
                        }
            }
            Require(result.Coverage.CoveredCellCount == BruteForce(masks, count), $"Ошибка максимума в сцене {trial}.");
            Require(result.IsGloballyOptimalForDiscreteModel && result.Radars.Count == count, "Неверный контракт результата.");
        }
    }

    /// <summary>Проверяет расчёт в масштабе размеров и радиусов из технического задания.</summary>
    internal static void CheckRealScale()
    {
        var scene = new Scene2D(R(0, 0, 10000, 10000), R(4500, 4500, 5500, 5500), new[] { R(6500, 5000, 6600, 5100) });
        var small = Solve(scene, 2, 3000, 500, 500);
        var large = Solve(scene, 2, 7000, 500, 500);
        Require(small.Coverage.CoveredCellCount > 0, "Пустое покрытие в реальном масштабе.");
        Require(large.Coverage.CoveredCellCount >= small.Coverage.CoveredCellCount, "Увеличение радиуса не может ухудшать максимум.");
        Require(large.Coverage.CoveredArea <= large.Coverage.ObservableArea, "Покрытие больше наблюдаемой области.");
    }
}
