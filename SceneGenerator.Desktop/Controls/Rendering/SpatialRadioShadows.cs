using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Media;
using RadarPlacement.Core.Geometry;
using RadarPlacement.Core.Spatial;

namespace SceneGenerator.Desktop.Controls.Rendering;

internal static class SpatialRadioShadows
{
    /// <summary>Строит горизонтальный срез радиотени на заданной отметке с учётом видимости из всех переданных радаров.</summary>
    public static Geometry? Create(SpatialScene scene, IReadOnlyList<SpatialRadar> radars, double elevation)
    {
        Geometry? blocked = null;
        Geometry? visible = null;
        foreach (var radar in radars.Distinct())
        {
            double height = Math.Abs(elevation - radar.Position.Z);
            if (height >= radar.Radius) continue;
            double radius = Math.Sqrt((radar.Radius - height) * (radar.Radius + height));
            var center = radar.Position;
            var disk = new EllipseGeometry(new Rect(center.X - radius, center.Y - radius, radius * 2, radius * 2));
            var shadow = ObstacleMask(scene.Obstacles, center, elevation, radius);
            if (shadow is not null)
                blocked = Join(blocked, new CombinedGeometry(GeometryCombineMode.Intersect, disk, shadow));
            visible = Join(visible, shadow is null ? disk : new CombinedGeometry(GeometryCombineMode.Exclude, disk, shadow));
        }
        if (blocked is null || visible is null) return null;

        // Подсвечиваем только точки в радиусе, видимость которых закрыта от всех радаров.
        Geometry hidden = new CombinedGeometry(GeometryCombineMode.Exclude, blocked, visible);
        var domain = new RectangleGeometry(ToRect(scene.Bounds));
        hidden = new CombinedGeometry(GeometryCombineMode.Intersect, hidden, domain);

        var buildings = new GeometryGroup { FillRule = FillRule.NonZero };
        foreach (var building in scene.Obstacles.Concat(scene.Roofs))
            if (elevation >= building.Bottom && elevation <= building.Roof)
            {
                var outline = new StreamGeometry();
                using (var context = outline.Open())
                    foreach (var ring in CoverageOverlay.Rings(building.Footprint))
                        CoverageOverlay.DrawRing(context, ring, default);
                buildings.Children.Add(outline);
            }
        return buildings.Children.Count == 0 ? hidden : new CombinedGeometry(GeometryCombineMode.Exclude, hidden, buildings);
    }

    /// <summary>Объединяет проекции препятствий от одного радара на плоскость среза.</summary>
    private static Geometry? ObstacleMask(IReadOnlyList<SpatialBuilding> obstacles, SpatialPoint radar,
        double elevation, double radius)
    {
        var bounds = PolygonClip.RectangleCorners(-radius, -radius, radius, radius);
        var origin = new Vector(radar.X, radar.Y);
        var geometry = new StreamGeometry();
        bool any = false;
        using var drawing = geometry.Open();
        drawing.SetFillRule(FillRule.NonZero);
        foreach (var obstacle in obstacles)
        {
            var footprint = obstacle.Footprint;
            if (footprint.MinX > radar.X + radius || footprint.MaxX < radar.X - radius ||
                footprint.MinY > radar.Y + radius || footprint.MaxY < radar.Y - radius) continue;
            if (footprint.Polygon is not null)
            {
                if (TryHeightInterval(radar.Z, elevation, obstacle, out double enter, out double exit))
                    any |= CoverageOverlay.DrawProjection(drawing, footprint, new(radar.X, radar.Y), bounds, enter, exit);
                continue;
            }
            var polygon = ProjectObstacle(bounds, obstacle, radar, elevation);
            if (polygon.Count < 3) continue;

            drawing.BeginFigure(polygon[0] + origin, isFilled: true);
            for (int index = 1; index < polygon.Count; index++) drawing.LineTo(polygon[index] + origin);
            drawing.EndFigure(isClosed: true);
            any = true;
        }
        return any ? geometry : null;
    }

    /// <summary>Проецирует тень препятствия на высоту среза и ограничивает её контуром в координатах радара.</summary>
    internal static IReadOnlyList<Point> ProjectObstacle(Point[] bounds, SpatialBuilding obstacle,
        SpatialPoint radar, double elevation) => TryHeightInterval(radar.Z, elevation, obstacle, out double enter, out double exit)
        ? ProjectFootprint(bounds, obstacle.Footprint, radar, enter, exit) : Array.Empty<Point>();

    /// <summary>Находит долю отрезка от радара до плоскости среза, попадающую в диапазон высот препятствия.</summary>
    private static bool TryHeightInterval(double start, double end, SpatialBuilding obstacle, out double enter, out double exit)
    {
        double direction = end - start;
        if (direction == 0)
        {
            enter = 0;
            exit = 1;
            return start >= obstacle.Bottom && start <= obstacle.Roof;
        }

        double first = (obstacle.Bottom - start) / direction;
        double last = (obstacle.Roof - start) / direction;
        enter = Math.Max(0, Math.Min(first, last));
        exit = Math.Min(1, Math.Max(first, last));
        return exit > 0 && enter <= exit;
    }

    /// <summary>Переводит ограничения проекции основания препятствия в полуплоскости среза.</summary>
    private static IReadOnlyList<Point> ProjectFootprint(Point[] bounds, Footprint2D footprint,
        SpatialPoint radar, double enter, double exit)
    {
        // t в интервале [enter, exit] задаёт пересечение луча с высотой здания.
        // Для масштаба s = 1/t проекция основания подчиняется minX*s <= x <= maxX*s
        // и аналогичным ограничениям по Y. Исключаем s попарным сравнением
        // нижних и верхних границ, чтобы отсечь срез без бесконечно длинных лучей.
        Span<Constraint> constraints =
        [
            new(1, 0, radar.X - footprint.MinX, 0), new(-1, 0, footprint.MaxX - radar.X, 0),
            new(0, 1, radar.Y - footprint.MinY, 0), new(0, -1, footprint.MaxY - radar.Y, 0),
            new(0, 0, 1, -1 / exit), new(0, 0, -1, enter > 0 ? 1 / enter : 0)
        ];
        int count = enter > 0 ? constraints.Length : constraints.Length - 1;
        IReadOnlyList<Point> polygon = bounds;
        for (int i = 0; i < count && polygon.Count >= 3; i++)
        {
            var lower = constraints[i];
            if (lower.Scale == 0)
                polygon = PolygonClip.HalfPlane(polygon, lower.Distance);
            if (lower.Scale <= 0) continue;
            for (int j = 0; j < count && polygon.Count >= 3; j++)
            {
                var upper = constraints[j];
                if (upper.Scale >= 0) continue;
                var boundary = lower.WithoutScale(upper);
                polygon = PolygonClip.HalfPlane(polygon, boundary.Distance);
            }
        }
        return polygon;
    }

    private static Geometry Join(Geometry? first, Geometry second) => first is null
        ? second : new CombinedGeometry(GeometryCombineMode.Union, first, second);

    private static Rect ToRect(Footprint2D bounds) => new(bounds.MinX, bounds.MinY, bounds.Width, bounds.Height);

    private readonly record struct Constraint(double X, double Y, double Scale, double Constant)
    {
        public double Distance(Point point) => X * point.X + Y * point.Y + Constant;

        public Constraint WithoutScale(Constraint upper) => new(
            Scale * upper.X - upper.Scale * X,
            Scale * upper.Y - upper.Scale * Y, 0,
            Scale * upper.Constant - upper.Scale * Constant);
    }
}
