using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Media;
using RadarPlacement.Core.Geometry;
using RadarPlacement.Core.Results;

namespace SceneGenerator.Desktop.Controls.Rendering;

internal static class CoverageOverlay
{
    /// <summary>Объединяет контуры видимости с вырезанными радиотенями. При индексе −1 использует все радары.</summary>
    public static Geometry? Create(RadarPlacementResult2D result, int radarIndex = -1)
    {
        Geometry? coverage = null;
        var radars = radarIndex >= 0 && radarIndex < result.Radars.Count
            ? new[] { result.Radars[radarIndex] } : result.Radars.AsEnumerable();
        foreach (var radar in radars.Distinct())
        {
            var center = new Point(radar.Position.X, radar.Position.Y);
            var bounds = new Rect(center.X - radar.Radius, center.Y - radar.Radius, 2 * radar.Radius, 2 * radar.Radius);
            Geometry visible = new EllipseGeometry(bounds);
            Geometry? shadows = CreateShadows(center, radar.Radius, result.Scene.Obstacles);
            if (shadows is not null)
                visible = new CombinedGeometry(GeometryCombineMode.Exclude, visible, shadows);

            coverage = coverage is null ? visible : new CombinedGeometry(GeometryCombineMode.Union, coverage, visible);
        }
        return coverage;
    }

    /// <summary>Строит объединённый силуэт теней препятствий в пределах квадрата, описанного вокруг круга покрытия.</summary>
    private static Geometry? CreateShadows(Point center, double radius, IReadOnlyList<Footprint2D> obstacles)
    {
        Point[] clipBounds = PolygonClip.RectangleCorners(-radius, -radius, radius, radius);
        var geometry = new StreamGeometry();
        bool hasShadows = false;
        using var drawing = geometry.Open();
        drawing.SetFillRule(FillRule.NonZero);

        foreach (var obstacle in obstacles)
        {
            double minX = obstacle.MinX - center.X;
            double minY = obstacle.MinY - center.Y;
            double maxX = obstacle.MaxX - center.X;
            double maxY = obstacle.MaxY - center.Y;
            if (minX > radius || minY > radius || maxX < -radius || maxY < -radius) continue;

            hasShadows |= DrawProjection(drawing, obstacle, center, clipBounds, 0, 1);
        }
        return hasShadows ? geometry : null;
    }

    // На срезе тень состоит из ближней проекции основания и полос, которые
    // описывают его рёбра при масштабировании от 1/exit до 1/enter.
    internal static bool DrawProjection(StreamGeometryContext drawing, Footprint2D shape, Point center,
        Point[] bounds, double enter, double exit)
    {
        bool any = false;
        foreach (var ring in Rings(shape))
        {
            var corners = ring.Select(p => new Point((p.X - center.X) / exit, (p.Y - center.Y) / exit)).ToArray();
            if (shape.Polygon is not null)
                DrawRing(drawing, corners, (Vector)center);
            for (int i = 0; i < corners.Length; i++)
            {
                var a = corners[i];
                var b = corners[(i + 1) % corners.Length];
                var shadow = ClipBehindEdge(bounds, a, b, enter / exit);
                if (shadow.Count < 3) continue;
                DrawRing(drawing, shadow, (Vector)center);
                any = true;
            }
        }
        return any || shape.Polygon is not null;
    }

    internal static IEnumerable<Point[]> Rings(Footprint2D shape)
    {
        if (shape.Polygon is not { } polygon)
        {
            yield return PolygonClip.RectangleCorners(shape.MinX, shape.MinY, shape.MaxX, shape.MaxY);
            yield break;
        }
        foreach (var ring in polygon.Holes.Prepend(polygon.Outer))
            yield return ring.Select(p => new Point(p.X, p.Y)).ToArray();
    }

    internal static void DrawRing(StreamGeometryContext drawing, IReadOnlyList<Point> ring, Vector offset)
    {
        drawing.BeginFigure(ring[0] + offset, isFilled: true);
        for (int i = 1; i < ring.Count; i++) drawing.LineTo(ring[i] + offset);
        drawing.EndFigure(isClosed: true);
    }

    /// <summary>Оставляет точки между лучами к концам ребра и за ребром относительно радара.</summary>
    private static IReadOnlyList<Point> ClipBehindEdge(Point[] bounds, Point start, Point end, double ratio)
    {
        var rayStart = (Vector)start;
        var rayEnd = (Vector)end;
        int orientation = Math.Sign(Vector.Cross(rayStart, rayEnd));
        if (orientation == 0) return [];

        var polygon = PolygonClip.HalfPlane(bounds, point => orientation * Vector.Cross(rayStart, (Vector)point));
        polygon = PolygonClip.HalfPlane(polygon, point => orientation * Vector.Cross((Vector)point, rayEnd));
        if (ratio > 0)
            polygon = PolygonClip.HalfPlane(polygon, p => orientation * Vector.Cross(end - start, ratio * (Vector)p - rayStart));
        return PolygonClip.HalfPlane(polygon, point => -orientation * Vector.Cross(end - start, point - start));
    }

}
