using RadarPlacement.Core.Configuration;
using RadarPlacement.Core.Discretization;
using RadarPlacement.Core.Geometry;
using RadarPlacement.Core.Models;
using RadarPlacement.Core.Optimization;
using RadarPlacement.Core.Results;

namespace RadarPlacement.Core;

/// <summary>Подготовка объёмной модели, видимость и точная оптимизация тем же поиском по битовым маскам.</summary>
public sealed class RadarPlacementSolver3D : IRadarPlacementSolver3D
{
    /// <summary>Возвращает максимум для выбранной сетки и позиций. Отмена прерывает расчёт исключением.</summary>
    public RadarPlacementResult3D Solve(Scene3D scene, RadarSettings2D radars,
        DiscretizationSettings2D? grid = null, SpatialSettings? spatial = null,
        IProgress<SolverProgress2D>? progress = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(radars);
        radars.Validate();
        grid ??= new DiscretizationSettings2D();
        spatial ??= new SpatialSettings();
        grid.Validate();
        spatial.Validate();
        cancellationToken.ThrowIfCancellationRequested();
        var candidates = new List<Point3D>();
        var owners = new List<int>();
        for (int i = 0; i < scene.Roofs.Count; i++)
        {
            var points = CandidatePositionGenerator3D.Generate(scene.Roofs[i], grid, spatial, cancellationToken);
            if (points.Count > grid.MaxCandidatePositions - candidates.Count)
                throw new DiscretizationLimitExceededException("Превышен лимит позиций всех КИИ. Увеличьте шаг.");
            candidates.AddRange(points);
            owners.AddRange(Enumerable.Repeat(i, points.Count));
        }
        progress?.Report(new SolverProgress2D(SolverPhase2D.PreparingGrid, 0, candidates.Count, 0, 0));
        var cells = new SamplingGrid3D(scene, grid, spatial, radars.Radius, candidates.Count, radars.RadarCount, cancellationToken);
        ulong[][] masks = VisibilityMasks3D.Compute(scene, candidates, cells, radars.Radius, progress, cancellationToken);
        int distinctCount = Math.Min(radars.RadarCount, candidates.Count);
        var search = new MaximumCoverageSearch(masks, distinctCount,
            cells.ObservableCount, cancellationToken, (visited, best) =>
                progress?.Report(new SolverProgress2D(SolverPhase2D.Searching, candidates.Count, candidates.Count, visited, best)));
        SearchResult searchResult = search.Run();
        RadarPlacementResult3D result = CreateResult(scene, radars, grid, spatial, candidates, owners, cells, masks, searchResult);
        cancellationToken.ThrowIfCancellationRequested();
        progress?.Report(new SolverProgress2D(SolverPhase2D.Completed, candidates.Count, candidates.Count,
            searchResult.VisitedNodes, searchResult.CoveredCount));
        return result;
    }

    /// <summary>Собирает установки, стоимость и объединение масок. Повтор позиции дополняет требуемое число радаров.</summary>
    private static RadarPlacementResult3D CreateResult(Scene3D scene, RadarSettings2D radars,
        DiscretizationSettings2D grid, SpatialSettings spatial, IReadOnlyList<Point3D> candidates, IReadOnlyList<int> owners,
        SamplingGrid3D cells, ulong[][] masks, SearchResult search)
    {
        var placed = new PlacedRadar3D[radars.RadarCount];
        var selected = new ulong[placed.Length][];
        var combined = new ulong[cells.WordCount];
        for (int i = 0; i < placed.Length; i++)
        {
            int index = search.Indices[i % search.Indices.Length];
            var point = candidates[index];
            // Вычитание координат double может дать 30 + машинная погрешность.
            double height = Math.Clamp(point.Z - scene.Roofs[owners[index]].RoofElevation, 0, SpatialSettings.MaximumTowerHeight);
            placed[i] = new PlacedRadar3D(point, radars.Radius, height, spatial.Cost(height)) { RoofIndex = owners[index] };
            selected[i] = masks[index];
            CoverageMask.UnionInto(combined, selected[i], combined);
        }
        var coverage = new CoverageMap3D(cells, combined, selected, search.CoveredCount);
        return new RadarPlacementResult3D(scene, radars, grid, spatial, placed, candidates,
            coverage, search.VisitedNodes, search.PrunedNodes);
    }
}
