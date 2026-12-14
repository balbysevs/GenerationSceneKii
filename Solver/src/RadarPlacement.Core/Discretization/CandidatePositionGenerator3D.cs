using RadarPlacement.Core.Configuration;
using RadarPlacement.Core.Geometry;

namespace RadarPlacement.Core.Discretization;

/// <summary>Комбинирует периметр и центр крыши с высотами вышек от нуля до 30 метров.</summary>
public static class CandidatePositionGenerator3D
{
    /// <summary>Строит неизменяемый список установок, включая обе крайние высоты, с проверкой общего лимита.</summary>
    public static IReadOnlyList<Point3D> Generate(Building3D kii, DiscretizationSettings2D grid,
        SpatialSettings spatial, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(kii);
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(spatial);
        grid.Validate();
        spatial.Validate();
        int divisions = GridMath.Divisions(30, spatial.TowerHeightStep, grid.MaxCandidatePositions);
        var positions = CandidatePositionGenerator2D.Generate(kii.Footprint, grid.CandidateStep, grid.MaxCandidatePositions);
        long count = (long)positions.Count * (divisions + 1L);
        if (count > grid.MaxCandidatePositions)
            throw new DiscretizationLimitExceededException($"Требуется {count} позиций с высотами, лимит — {grid.MaxCandidatePositions}.");
        var result = new List<Point3D>((int)count);
        // Высоты идут от низких к высоким для воспроизводимого выбора при равенстве масок.
        for (int level = 0; level <= divisions; level++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            double height = 30.0 * level / divisions;
            foreach (var point in positions)
                result.Add(new(point.X, point.Y, kii.RoofElevation + height));
        }
        if (result.Distinct().Count() != result.Count)
            throw new ArgumentException("Координаты слишком велики для заданного шага высот.");
        return result.AsReadOnly();
    }
}
