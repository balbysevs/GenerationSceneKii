using RadarPlacement.Core;
using RadarPlacement.Core.Configuration;
using RadarPlacement.Core.Results;
using static CoreFixtures;

internal static class SpatialGridChecks
{
    /// <summary>Проверяет объёмы, объединение покрытий и доступ к каждому горизонтальному слою.</summary>
    internal static void Map()
    {
        var result = SpatialFixtures.Solve();
        var map = result.Coverage;
        int observable = 0;
        int covered = 0;
        for (int z = 0; z < map.Layers; z++)
        for (int y = 0; y < map.Rows; y++)
        for (int x = 0; x < map.Columns; x++)
        {
            var state = map.GetCellState(x, y, z);
            if (state != CoverageCellState2D.Excluded) observable++;
            bool any = Enumerable.Range(0, result.Radars.Count).Any(r => map.IsCoveredByRadar(r, x, y, z));
            Require(any == (state == CoverageCellState2D.Covered), "Объединение масок неверно.");
            if (any) covered++;
        }
        Require(covered == map.CoveredCellCount && observable == map.SampledObservableCellCount, "Неверные счётчики.");
        Near(map.CoveredVolume, covered * map.CellWidth * map.CellDepth * map.CellHeight);
        Near(map.ObservableVolume!.Value, observable * map.CellVolume);
        Throws<ArgumentOutOfRangeException>(() => map.GetCellCenter(0, 0, map.Layers));
        Throws<ArgumentOutOfRangeException>(() => map.IsCoveredByRadar(result.Radars.Count, 0, 0, 0));
        Throws<NotSupportedException>(() => ((IList<PlacedRadar3D>)result.Radars)[0] = result.Radars[0]);
    }

    /// <summary>Проверяет конечный предел расчёта при бесконечном небе и отсутствие ложного процента.</summary>
    internal static void Unbounded()
    {
        var result = SpatialFixtures.Solve(SpatialFixtures.Scene(null), radius: 5);
        var map = result.Coverage;
        Require(map.IsUnbounded && map.CoveragePercent is null && map.ObservableVolume is null, "Бесконечность потеряна.");
        Near(map.SampledUpperElevation, result.Scene.CriticalInfrastructure.RoofElevation + 30 + 5);
        Require(map.CoveredVolume > 0 && double.IsFinite(map.CoveredVolume), "Неверный конечный объём покрытия.");
        var shifted = new RadarPlacement.Core.Models.Scene3D(R(0, 0, 8, 8),
            new(R(1, 1, 3, 3), 100, 2), groundElevation: 100, upperElevation: 108);
        var finite = SpatialFixtures.Solve(shifted);
        Near(finite.Coverage.GetCellCenter(0, 0, 0).Z, 101);
    }

    /// <summary>Проверяет отмену, точность и лимиты объёмной сетки и пространства кандидатов.</summary>
    internal static void LimitsAndCancellation()
    {
        Throws<DiscretizationLimitExceededException>(() => SpatialFixtures.Solve(grid: new() { MaxCandidatePositions = 5 }));
        Throws<DiscretizationLimitExceededException>(() => SpatialFixtures.Solve(grid: new() { MaxGridCells = 1 }));
        Throws<DiscretizationLimitExceededException>(() => SpatialFixtures.Solve(grid: new() { MaxBitsetBytes = 1 }));
        Throws<DiscretizationLimitExceededException>(() => SpatialFixtures.Solve(spatial: new() { VerticalCoverageStep = 1e-100 }));
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        Throws<OperationCanceledException>(() => SpatialFixtures.Solve(token: cancel.Token));
        foreach (var phase in new[] { SolverPhase2D.ComputingVisibility, SolverPhase2D.Searching })
        {
            using var during = new CancellationTokenSource();
            var progress = new InlineProgress(p => { if (p.Phase == phase) during.Cancel(); });
            Throws<OperationCanceledException>(() => SpatialFixtures.Solve(progress: progress, token: during.Token));
        }
        var phases = new List<SolverPhase2D>();
        SpatialFixtures.Solve(progress: new InlineProgress(p => phases.Add(p.Phase)));
        Require(phases[0] == SolverPhase2D.PreparingGrid && phases[^1] == SolverPhase2D.Completed, "Неверный прогресс.");
    }
}
