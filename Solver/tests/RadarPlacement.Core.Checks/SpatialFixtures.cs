using RadarPlacement.Core;
using RadarPlacement.Core.Configuration;
using RadarPlacement.Core.Geometry;
using RadarPlacement.Core.Models;
using RadarPlacement.Core.Results;

internal static class SpatialFixtures
{
    /// <summary>Создаёт небольшую сцену с КИИ и высокой помехой для объёмных проверок.</summary>
    internal static Scene3D Scene(double? top = 8) => new(
        new Rectangle2D(0, 0, 8, 8), new Building3D(new Rectangle2D(1, 1, 3, 3), 0, 2),
        new[] { new Building3D(new Rectangle2D(4, 1, 5, 4), 0, 4) }, upperElevation: top);

    /// <summary>Запускает ядро на грубой сетке с заданным количеством радаров.</summary>
    internal static RadarPlacementResult3D Solve(Scene3D? scene = null, int count = 2, double radius = 5,
        DiscretizationSettings2D? grid = null, SpatialSettings? spatial = null,
        IProgress<SolverProgress2D>? progress = null, CancellationToken token = default) =>
        new RadarPlacementSolver3D().Solve(scene ?? Scene(), new() { RadarCount = count, Radius = radius },
            grid ?? new() { CandidateStep = 4, CoverageStep = 2 },
            spatial ?? new() { TowerHeightStep = 30, VerticalCoverageStep = 2 }, progress, token);
}
