using RadarPlacement.Core.Configuration;
using RadarPlacement.Core.Discretization;
using RadarPlacement.Core.Optimization;

namespace RadarPlacement.Core.Spatial;

/// <summary>Вычислительный контракт для расчёта 3D без зависимостей от интерфейса.</summary>
public interface ISpatialRadarSolver
{
    /// <summary>Подбирает позиции и высоты, максимизирующие объём покрытия в заданной сетке.</summary>
    SpatialPlacementResult Solve(SpatialScene scene, RadarSettings2D radarSettings, SpatialDiscretization settings,
        IProgress<SolverProgress2D>? progress = null, CancellationToken cancellationToken = default);
}

/// <summary>Точная оптимизация покрытия по битовым маскам видимости в 3D.</summary>
public sealed class SpatialRadarSolver : ISpatialRadarSolver
{
    /// <inheritdoc />
    public SpatialPlacementResult Solve(SpatialScene scene, RadarSettings2D radarSettings, SpatialDiscretization settings,
        IProgress<SolverProgress2D>? progress = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(radarSettings);
        ArgumentNullException.ThrowIfNull(settings);
        radarSettings.Validate();
        settings.Validate();
        cancellationToken.ThrowIfCancellationRequested();

        var candidates = CreateCandidates(scene, radarSettings.Radius, settings);
        int count = candidates.Length;
        progress?.Report(new(SolverPhase2D.PreparingGrid, 0, count, 0, 0));
        var grid = new SpatialGrid(scene, settings, radarSettings.Radius, count, radarSettings.RadarCount, cancellationToken);
        var masks = new ulong[count][];
        for (int candidate = 0; candidate < count; candidate++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report(new(SolverPhase2D.ComputingVisibility, candidate, count, 0, 0));
            masks[candidate] = VisibleCells(candidates[candidate], scene, grid, cancellationToken);
        }
        var search = new MaximumCoverageSearch(masks, Math.Min(radarSettings.RadarCount, count), grid.ObservableCount,
            cancellationToken, (visited, best) => progress?.Report(new(SolverPhase2D.Searching, count, count, visited, best))).Run();
        var radars = new SpatialRadar[radarSettings.RadarCount];
        var combined = new ulong[grid.WordCount];
        var individual = new ulong[radars.Length][];
        for (int index = 0; index < radars.Length; index++)
        {
            int candidate = search.Indices[index % search.Indices.Length];
            radars[index] = candidates[candidate];
            individual[index] = masks[candidate];
            CoverageMask.UnionInto(combined, individual[index], combined);
        }
        cancellationToken.ThrowIfCancellationRequested();
        progress?.Report(new(SolverPhase2D.Completed, count, count, search.VisitedNodes, search.CoveredCount));
        return new SpatialPlacementResult(scene, radarSettings, settings, radars,
            new SpatialCoverage(grid, combined, individual, scene.Ceiling is null, search.CoveredCount));
    }

    /// <summary>Перебирает точки на крыше для каждой допустимой высоты вышки с учётом лимита позиций.</summary>
    private static SpatialRadar[] CreateCandidates(SpatialScene scene, double radius, SpatialDiscretization settings)
    {
        int limit = settings.Horizontal.MaxCandidatePositions;
        int intervals = GridMath.Divisions(SpatialRadar.MaximumTowerHeight, settings.TowerStep, limit);
        if (intervals >= limit)
            throw new DiscretizationLimitExceededException("Слишком много высот вышек. Увеличьте шаг высоты.");
        var positions = CandidatePositionGenerator2D.GenerateAll(scene.Roofs.Select(b => b.Footprint), settings.Horizontal.CandidateStep,
            limit / (intervals + 1));
        var candidates = new SpatialRadar[positions.Length * (intervals + 1)];
        int index = 0;
        for (int level = 0; level <= intervals; level++)
        {
            double height = SpatialRadar.MaximumTowerHeight * level / intervals;
            foreach (var (point, indexRoof) in positions)
            {
                var roof = scene.Roofs[indexRoof];
                double z = roof.Roof + height;
                if (!double.IsFinite(z)) throw new ArgumentException("Высота установки выходит за диапазон координат.");
                candidates[index++] = new SpatialRadar(new SpatialPoint(point.X, point.Y, z), radius, height) { TowerPrice = settings.TowerPrice, ObjectId = roof.Footprint.ObjectId };
            }
        }
        return candidates;
    }

    /// <summary>Строит битовую маску свободных ячеек в радиусе радара с прямой видимостью.</summary>
    private static ulong[] VisibleCells(SpatialRadar radar, SpatialScene scene, SpatialGrid grid, CancellationToken token)
    {
        var mask = new ulong[grid.WordCount];
        double radiusSquared = radar.Radius * radar.Radius;
        for (int index = 0; index < grid.CellCount; index++)
        {
            if ((index & 255) == 0) token.ThrowIfCancellationRequested();
            ulong bit = 1UL << (index & 63);
            if ((grid.Observable[index >> 6] & bit) == 0) continue;
            var target = grid.GetCenter(index);
            double x = target.X - radar.Position.X, y = target.Y - radar.Position.Y, z = target.Z - radar.Position.Z;
            if (x * x + y * y + z * z <= radiusSquared && IsUnobstructed(scene, radar.Position, x, y, z))
                mask[index >> 6] |= bit;
        }
        return mask;
    }

    private static bool IsUnobstructed(SpatialScene scene, SpatialPoint start, double dx, double dy, double dz)
    {
        foreach (var building in scene.Obstacles)
            if (SpatialVisibility.BlocksSegment(building, start, dx, dy, dz)) return false;
        return true;
    }
}
