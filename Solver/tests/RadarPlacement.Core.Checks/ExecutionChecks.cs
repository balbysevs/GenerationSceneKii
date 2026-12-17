using RadarPlacement.Core;
using RadarPlacement.Core.Configuration;
using RadarPlacement.Core.Geometry;
using RadarPlacement.Core.Optimization;
using RadarPlacement.Core.Results;
using static CoreFixtures;

internal static class ExecutionChecks
{
    /// <summary>Проверяет обработку отмены до расчёта, во время подготовки видимости и при поиске.</summary>
    internal static void CheckCancellation()
    {
        var solver = new RadarPlacementSolver2D();
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        Throws<OperationCanceledException>(() => solver.Solve(Example(), new(), cancellationToken: cancelled.Token));
        using var during = new CancellationTokenSource();
        bool completed = false;
        var progress = new InlineProgress(value =>
        {
            if (value.Phase == SolverPhase2D.ComputingVisibility) during.Cancel();
            if (value.Phase == SolverPhase2D.Completed) completed = true;
        });
        Throws<OperationCanceledException>(() => solver.Solve(Example(), new(), new() { CoverageStep = 1 }, progress, during.Token));
        Require(!completed, "Отмена не должна выдавать Completed.");
        using var searching = new CancellationTokenSource();
        ulong[][] masks = { new[] { 0b00011111UL }, new[] { 0b00100111UL }, new[] { 0b11011000UL } };
        var search = new MaximumCoverageSearch(masks, 2, 10, searching.Token,
            (visited, _) => { if (visited > 0) searching.Cancel(); });
        Throws<OperationCanceledException>(() => search.Run());
    }

    /// <summary>Проверяет порядок стадий и финальное сообщение прогресса.</summary>
    internal static void CheckProgress()
    {
        var updates = new List<SolverProgress2D>();
        var result = new RadarPlacementSolver2D().Solve(Example(), new() { RadarCount = 2, Radius = 4 },
            new() { CandidateStep = 1, CoverageStep = 1 }, new InlineProgress(updates.Add));
        Require(updates[0].Phase == SolverPhase2D.PreparingGrid && updates[^1].Phase == SolverPhase2D.Completed, "Неверные стадии начала/конца.");
        Require(updates.Any(p => p.Phase == SolverPhase2D.Searching), "Отсутствует стадия поиска.");
        Require(updates[^1].BestCoveredCellCount == result.Coverage.CoveredCellCount, "Прогресс не совпадает с результатом.");
    }

    /// <summary>Сравнивает результаты повторных и параллельных вызовов одного решателя.</summary>
    internal static void CheckDeterminism()
    {
        var solver = new RadarPlacementSolver2D();
        var scene = Example();
        var settings = new RadarSettings2D { RadarCount = 3, Radius = 4 };
        var grid = new DiscretizationSettings2D { CandidateStep = 1, CoverageStep = 1 };
        var expected = solver.Solve(scene, settings, grid);
        Parallel.For(0, 8, _ =>
        {
            var result = solver.Solve(scene, settings, grid);
            Require(result.Radars.SequenceEqual(expected.Radars), "Позиции должны быть воспроизводимыми.");
            Require(result.Coverage.CoveredCellCount == expected.Coverage.CoveredCellCount, "Параллельные вызовы влияют друг на друга.");
        });
    }

    /// <summary>Проверяет защиту коллекций результата от внешнего изменения.</summary>
    internal static void CheckReadOnlyResults()
    {
        var result = Solve(Example());
        Throws<NotSupportedException>(() => ((IList<PlacedRadar2D>)result.Radars).Clear());
        Throws<NotSupportedException>(() => ((IList<Point2D>)result.CandidatePositions).Clear());
        Throws<NotSupportedException>(() => ((IList<Footprint2D>)result.Scene.Obstacles).Clear());
    }
}
