using RadarPlacement.Core;
using RadarPlacement.Core.Configuration;
using RadarPlacement.Core.Discretization;
using RadarPlacement.Core.Geometry;
using RadarPlacement.Core.Spatial;
using static CoreFixtures;

internal static class SpatialChecks
{
    private static readonly SpatialDiscretization Steps = new()
    {
        Horizontal = new() { CandidateStep = 1, CoverageStep = 1 },
        VerticalStep = 1,
        TowerStep = 5
    };

    internal static void CheckOptimum()
    {
        var scene = Example(ceiling: 6);
        var settings = new RadarSettings2D { Radius = 4.5, RadarCount = 2 };
        var result = new SpatialRadarSolver().Solve(scene, settings, Steps);
        var cells = (from z in Enumerable.Range(0, 6)
                     from y in Enumerable.Range(0, 4)
                     from x in Enumerable.Range(0, 8)
                     select new SpatialPoint(x + 0.5, y + 0.5, z + 0.5)).ToArray();
        var candidates = CandidatePositionGenerator2D.Generate(scene.Kii.Footprint, 1)
            .SelectMany(position => Enumerable.Range(0, 7).Select(level =>
                new SpatialPoint(position.X, position.Y, scene.Kii.Roof + level * 5))).ToArray();
        var masks = candidates.Select(radar => cells.Select(cell => Visible(scene, radar, cell, settings.Radius)).ToArray()).ToArray();
        int maximum = 0;
        for (int first = 0; first < candidates.Length; first++)
        for (int second = first + 1; second < candidates.Length; second++)
            maximum = Math.Max(maximum, masks[first].Zip(masks[second]).Count(pair => pair.First || pair.Second));

        Require(result.Coverage.CoveredCellCount == maximum && result.Coverage.CoveredVolume == maximum,
            "Объём двух радаров должен совпасть с независимым полным перебором.");
        Require(result.Coverage.CoveredIndices().Count() == maximum, "Маска должна соответствовать покрытому объёму.");
        Require(result.Radars.Count == 2 && result.Radars.All(radar => radar.Position.Z == scene.Kii.Roof + radar.TowerHeight),
            "Координата радара должна включать высоту крыши и вышки.");
        Require(result.TowerCost == result.Radars.Sum(radar => radar.TowerCost), "Стоимость вышек должна суммироваться.");
    }

    internal static void CheckOpenSkyAndLimits()
    {
        var scene = Example(ceiling: null);
        var solver = new SpatialRadarSolver();
        var settings = new RadarSettings2D { Radius = 4.5 };
        var result = solver.Solve(scene, settings, Steps);
        Require(result.Coverage.CoveragePercent is null && result.Coverage.ObservableVolume is null,
            "Над сценой без потолка не должно быть процента покрытия или конечного наблюдаемого объёма.");
        Require(result.Coverage.UpperLimit == scene.Kii.Roof + 30 + settings.Radius && result.Coverage.CoveredVolume > 0,
            "Сетка должна включать максимальный диапазон по высоте и давать конечный покрытый объём.");
        Require(result.Coverage.PreviewPoints(10).Count() <= 10, "Предпросмотр должен соблюдать ограничение размера.");
        Throws<DiscretizationLimitExceededException>(() => solver.Solve(scene, settings, Steps with { VerticalStep = double.Epsilon }));
        Throws<OperationCanceledException>(() => solver.Solve(scene, settings, Steps, cancellationToken: new CancellationToken(true)));
    }

    private static SpatialScene Example(double? ceiling) => new(new(0, 0, 8, 4), 0, ceiling,
        new SpatialBuilding(new(1, 1, 2, 2), 0, 1), [new SpatialBuilding(new(4, 0, 5, 4), 0, 4)]);

    private static bool Visible(SpatialScene scene, SpatialPoint start, SpatialPoint end, double radius)
    {
        double dx = end.X - start.X, dy = end.Y - start.Y, dz = end.Z - start.Z;
        if (dx * dx + dy * dy + dz * dz > radius * radius || Contains(scene.Kii, end)) return false;
        foreach (var wall in scene.Obstacles)
        {
            var cuts = new List<double> { 0, 1 };
            AddPlaneCuts(cuts, start.X, dx, wall.Footprint.MinX, wall.Footprint.MaxX);
            AddPlaneCuts(cuts, start.Y, dy, wall.Footprint.MinY, wall.Footprint.MaxY);
            AddPlaneCuts(cuts, start.Z, dz, wall.Bottom, wall.Roof);
            cuts.Sort();
            // Принадлежность параллелепипеду постоянна между пересечениями его плоскостей.
            var midpoints = cuts.Zip(cuts.Skip(1), (left, right) => (left + right) / 2);
            if (cuts.Concat(midpoints).Any(t => t > 0 && Contains(wall, new(start.X + dx * t, start.Y + dy * t, start.Z + dz * t))))
                return false;
        }
        return true;
    }

    private static bool Contains(SpatialBuilding wall, SpatialPoint point) =>
        wall.Footprint.Contains(new Point2D(point.X, point.Y)) && point.Z >= wall.Bottom && point.Z <= wall.Roof;

    private static void AddPlaneCuts(List<double> cuts, double start, double direction, double min, double max)
    {
        if (direction == 0) return;
        foreach (double plane in new[] { min, max })
        {
            double t = (plane - start) / direction;
            if (t > 0 && t < 1) cuts.Add(t);
        }
    }
}
