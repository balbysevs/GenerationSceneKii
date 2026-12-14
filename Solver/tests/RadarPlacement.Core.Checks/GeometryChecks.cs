using RadarPlacement.Core.Discretization;
using RadarPlacement.Core.Geometry;
using RadarPlacement.Core.Models;
using static CoreFixtures;

internal static class GeometryChecks
{
    /// <summary>Проверяет отклонение некорректных координат и размеров геометрических объектов.</summary>
    internal static void CheckGeometryValidation()
    {
        Throws<ArgumentOutOfRangeException>(() => new Point2D(double.NaN, 0));
        Throws<ArgumentOutOfRangeException>(() => new Point2D(0, double.PositiveInfinity));
        Throws<ArgumentException>(() => R(1, 0, 1, 1));
        Throws<ArgumentException>(() => R(0, 0, -1, 1));
        Throws<ArgumentException>(() => R(0, 0, double.PositiveInfinity, 1));
        Throws<ArgumentException>(() => R(-double.MaxValue, 0, double.MaxValue, 1));
        Near(new Point2D(0, 0).DistanceTo(new(3, 4)), 5);
        Near(R(10, 20, 110, 70).Area, 5000);
    }

    /// <summary>Проверяет границы сцены, пересечения зданий и независимость от исходного списка помех.</summary>
    internal static void CheckSceneValidation()
    {
        Throws<ArgumentException>(() => new Scene2D(R(0, 0, 10, 10), R(-1, 1, 2, 2)));
        Throws<ArgumentException>(() => new Scene2D(R(0, 0, 10, 10), R(1, 1, 2, 2), new[] { R(9, 9, 11, 11) }));
        Throws<ArgumentException>(() => new Scene2D(R(0, 0, 10, 10), R(1, 1, 3, 3), new[] { R(2, 2, 4, 4) }));
        Throws<ArgumentException>(() => new Scene2D(R(0, 0, 10, 10), R(1, 1, 2, 2), new[] { R(5, 5, 7, 7), R(6, 6, 8, 8) }));
        var obstacles = new List<Rectangle2D> { R(4, 2, 5, 4) };
        var scene = new Scene2D(R(0, 0, 10, 10), R(2, 2, 4, 4), obstacles);
        obstacles.Clear();
        Require(scene.Obstacles.Count == 1, "Сцена не должна зависеть от изменения входного списка.");
        Require(!scene.IsObservable(new(4, 3)), "Граница здания исключается из наблюдаемой области.");
    }

    /// <summary>Проверяет углы, центр, порядок и фактический интервал позиций на крыше.</summary>
    internal static void CheckCandidates()
    {
        var kii = R(-2, 4, 8, 10);
        var points = CandidatePositionGenerator2D.Generate(kii, 3);
        Require(points.Count == 13 && points.Distinct().Count() == 13, "Ожидалось 12 точек периметра и центр.");
        Require(points[0] == new Point2D(-2, 4) && points[^1] == kii.Center, "Неверные начало/центр.");
        foreach (var corner in new[] { new Point2D(-2, 4), new(8, 4), new(8, 10), new(-2, 10) })
            Require(points.Contains(corner), "Потерян угол.");
        for (int i = 0; i < points.Count - 1; i++)
        {
            Point2D p = points[i];
            Require(p.X == kii.MinX || p.X == kii.MaxX || p.Y == kii.MinY || p.Y == kii.MaxY, "Кандидат вне края.");
            Require(p.DistanceTo(points[(i + 1) % (points.Count - 1)]) <= 3, "Превышен шаг периметра.");
        }
    }

    /// <summary>Проверяет дальность радара, экранирование помехой и прозрачность КИИ.</summary>
    internal static void CheckVisibility()
    {
        var scene = Example();
        Require(!Visibility2D.CanObserve(scene, new(3, 3), new(8, 3), 100), "Помеха не закрыла луч.");
        Require(Visibility2D.CanObserve(scene, new(3, 3), new(0, 3), 3), "КИИ не должен закрывать обзор; граница круга включена.");
        Require(!Visibility2D.CanObserve(scene, new(3, 3), new(0, 3), 2.99), "Точка вне радиуса.");
        Require(Visibility2D.CanObserve(scene, new(3, 3), new(8, 8), 100), "Свободный луч должен проходить.");
        Require(!Visibility2D.CanObserve(scene, new(3, 3), new(3, 3), 100), "Внутренность КИИ не наблюдается.");
        Require(!Visibility2D.CanObserve(scene, new(3, 3), new(5, 3), 100), "Граница помехи не наблюдается.");
        Require(!Visibility2D.CanObserve(scene, new(3, 3), new(-1, 1), 100), "Точка за границами сцены.");
    }

    /// <summary>Проверяет лучи вдоль границы помехи, касание угла и выход из граничной точки.</summary>
    internal static void CheckBoundaryRays()
    {
        var tangent = new Scene2D(R(0, 0, 10, 10), R(2, 2, 4, 4), new[] { R(4, 5, 5, 6) });
        Require(!Visibility2D.CanObserve(tangent, new(3, 3), new(7, 7), 100), "Касание угла помехи закрывает луч.");
        Require(Visibility2D.CanObserve(tangent, new(3, 3), new(3, 9), 100), "Параллельный свободный луч.");
        Require(Visibility2D.CanObserve(tangent, new(3, 3), new(0, 0), 100), "Помеха позади луча не мешает.");
        var touching = new Scene2D(R(0, 0, 10, 10), R(2, 2, 4, 4), new[] { R(4, 2, 5, 4) });
        Require(Visibility2D.CanObserve(touching, new(4, 3), new(1, 1), 100), "Касание только в начале не перекрывает исходящий луч.");
        Require(!Visibility2D.CanObserve(touching, new(4, 3), new(8, 3), 100), "Входящий в помеху луч должен перекрываться.");
    }
}
