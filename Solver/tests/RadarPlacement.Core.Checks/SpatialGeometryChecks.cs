using RadarPlacement.Core.Configuration;
using RadarPlacement.Core.Discretization;
using RadarPlacement.Core.Geometry;
using RadarPlacement.Core.Models;
using static CoreFixtures;

internal static class SpatialGeometryChecks
{
    internal static void MultipleRoofs()
    {
        var shell = new Point2D[] { new(1, 1), new(9, 1), new(9, 9), new(1, 9) };
        var hole = new Point2D[] { new(3, 3), new(7, 3), new(7, 7), new(3, 7) };
        var courtyard = Footprint2D.FromRings(shell, new[] { hole });
        var triangle = Footprint2D.FromRings(new Point2D[] { new(12, 1), new(18, 1), new(12, 7) },
            Array.Empty<Point2D[]>());
        Require(!courtyard.Contains(new(5, 5)) && courtyard.Contains(courtyard.Center), "Центр попал во двор.");
        var plain = new Scene2D(R(0, 0, 20, 10), courtyard, new[] { triangle });
        Require(plain.IsObservable(new(5, 5)), "Двор исключён из наблюдаемой области.");
        Require(Visibility2D.CanObserve(plain, new(15, 6), new(19, 6), 10), "Ложная тень от габаритов.");
        Require(!Visibility2D.CanObserve(plain, new(10, 2), new(19, 2), 10), "Луч прошёл сквозь помеху.");
        var wall = new Building3D(courtyard, 0, 8);
        Require(!Visibility3D.BlocksSegment(wall, new(5, 5, 10), new(5, 5, 1)), "Луч во дворе перекрыт.");
        Require(Visibility3D.BlocksSegment(wall, new(5, 5, 6), new(10, 5, 6)), "Луч прошёл сквозь стену двора.");
        var roofs = new Scene3D(R(0, 0, 20, 10), wall, upperElevation: 20,
            additionalRoofs: new[] { new Building3D(triangle, 0, 14) });
        var result = SpatialFixtures.Solve(roofs, radius: 3000, count: 10,
            grid: new() { CandidateStep = 100, CoverageStep = 5 }, spatial: new() { TowerHeightStep = 30, VerticalCoverageStep = 10 });
        Require(result.Scene.WithOpenSky().Roofs.Count == 2, "Открытое небо потеряло крышу.");
        foreach (var radar in result.Radars)
        {
            var roof = roofs.Roofs[radar.RoofIndex];
            Require(roof.Footprint.Contains(radar.Position.Horizontal) &&
                radar.Position.Z == roof.RoofElevation + radar.TowerHeight, "Неверная крыша или высота вышки.");
        }
    }

    /// <summary>Проверяет сферическую дальность, полёт над крышей, касания и прозрачность КИИ.</summary>
    internal static void Visibility()
    {
        var scene = SpatialFixtures.Scene();
        Require(!Visibility3D.CanObserve(scene, new(2, 2, 2), new(6, 2, 2), 10), "Помеха не закрыла луч.");
        Require(Visibility3D.CanObserve(scene, new(2, 2, 5), new(6, 2, 5), 10), "Луч над крышей закрыт.");
        Require(!Visibility3D.CanObserve(scene, new(2, 2, 4), new(6, 2, 4), 10), "Касание крыши должно закрывать луч.");
        Require(Visibility3D.CanObserve(scene, new(2, 2, 2), new(0, 2, 1), 10), "КИИ перекрыл видимость.");
        Require(!scene.IsObservable(new(4.5, 2, 3)) && scene.IsObservable(new(4.5, 2, 5)), "Воздух над зданием исключён.");
        Require(Visibility3D.CanObserve(scene, new(0, 0, 0), new(0, 3, 4), 5), "Граница сферы исключена.");
        Require(!Visibility3D.CanObserve(scene, new(0, 0, 0), new(0, 3, 4), 4.99), "Дальность рассчитана по плоскости.");
        Require(Visibility3D.CanObserve(scene, new(4, 2, 2), new(3.5, 2, 2), 5), "Выход от стены должен быть открыт.");
        Throws<ArgumentOutOfRangeException>(() => Visibility3D.CanObserve(scene, new(), new(), double.NaN));
    }

    /// <summary>Проверяет пространственную геометрию, диапазоны настроек и неизменяемость списка зданий.</summary>
    internal static void Validation()
    {
        Throws<ArgumentException>(() => new Point3D(0, 0, double.PositiveInfinity));
        Throws<ArgumentException>(() => new Building3D(R(0, 0, 1, 1), 0, 0));
        Throws<ArgumentException>(() => SpatialFixtures.Scene(1));
        Throws<ArgumentException>(() => SpatialFixtures.Scene(double.PositiveInfinity));
        Throws<ArgumentException>(() => new Scene3D(R(0, 0, 8, 8), new(R(1, 1, 2, 2), -1, 2)));
        var raised = new Scene3D(R(0, 0, 8, 8), new(R(1, 1, 2, 2), 1, 2));
        Require(raised.IsObservable(new(1.5, 1.5, .5)) && !raised.IsObservable(new(1.5, 1.5, 1.5)),
            "Не учтена высота основания OSM.");
        Throws<ArgumentException>(() => new SpatialSettings { TowerHeightStep = 0 }.Validate());
        Throws<ArgumentException>(() => new SpatialSettings { VerticalCoverageStep = double.NaN }.Validate());
        Throws<ArgumentOutOfRangeException>(() => new SpatialSettings { TowerCostAt30Meters = -1 }.Validate());
        var buildings = new List<Building3D> { new(R(4, 4, 5, 5), 0, 2) };
        var scene = new Scene3D(R(0, 0, 8, 8), new(R(1, 1, 2, 2), 0, 2), buildings);
        buildings.Clear();
        Require(scene.Obstacles.Count == 1, "Изменение списка повредило сцену.");

        var raisedObstacle = new Building3D(R(4, 1, 5, 3), 2, 2);
        var nearby = new Scene3D(R(0, 0, 8, 8), new(R(1, 1, 2, 2), 1, 2), new[] { raisedObstacle }, upperElevation: 5);
        Require(nearby.IsObservable(new(4.5, 2, 1)) && !nearby.IsObservable(new(4.5, 2, 2)),
            "Воздух под приподнятой помехой свободен, её нижняя грань исключается.");
        Require(Visibility3D.CanObserve(nearby, new(3, 2, 1), new(6, 2, 1), 10) &&
            !Visibility3D.CanObserve(nearby, new(3, 2, 2), new(6, 2, 2), 10),
            "Луч проходит под зданием, касание нижней грани закрывает видимость.");
    }

    /// <summary>Проверяет нулевую и максимальную вышки, центр крыши и фактические шаги высот.</summary>
    internal static void Candidates()
    {
        var scene = SpatialFixtures.Scene();
        var points = CandidatePositionGenerator3D.Generate(scene.CriticalInfrastructure,
            new() { CandidateStep = 10 }, new() { TowerHeightStep = 7 });
        Require(points.Count == 30 && points.Distinct().Count() == 30, "Неверное число кандидатов.");
        Near(points.Min(p => p.Z), 2);
        Near(points.Max(p => p.Z), 32);
        Require(points.Contains(new Point3D(2, 2, 2)) && points.Contains(new Point3D(2, 2, 32)), "Отсутствует центр.");
        var heights = points.Select(p => p.Z).Distinct().Order().ToArray();
        Require(heights.Zip(heights.Skip(1), (a, b) => b - a).All(step => step <= 7), "Шаг высот превышен.");
        var prices = new SpatialSettings();
        Require(prices.Cost(0) == 0 && prices.Cost(15) == 200000 && prices.Cost(30) == 400000, "Ошибка стоимости.");
    }
}
