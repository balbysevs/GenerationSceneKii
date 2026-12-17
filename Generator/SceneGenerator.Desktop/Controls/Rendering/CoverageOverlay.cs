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
    /// <summary>Проецирует покрытые объёмные ячейки на XY, объединяя их по высоте.</summary>
    public static Geometry? Create(RadarPlacementResult3D result, int radarIndex = -1)
    {
        CoverageMap3D map = result.Coverage;
        int planeSize = map.Rows * map.Columns;
        var covered = new bool[planeSize];
        bool any = false;
        int? radar = radarIndex >= 0 && radarIndex < result.Radars.Count ? radarIndex : null;
        foreach (int index in map.CoveredIndices(radar))
        {
            covered[index % planeSize] = true;
            any = true;
        }
        if (!any) return null;

        var geometry = new StreamGeometry();
        using var drawing = geometry.Open();
        for (int row = 0; row < map.Rows; row++)
        {
            int offset = row * map.Columns;
            double y = map.Bounds.MinY + row * map.CellDepth;
            int column = 0;
            while (column < map.Columns)
            {
                if (!covered[offset + column])
                {
                    column++;
                    continue;
                }

                int first = column++;
                while (column < map.Columns && covered[offset + column]) column++;
                double left = map.Bounds.MinX + first * map.CellWidth;
                double right = map.Bounds.MinX + column * map.CellWidth;
                drawing.BeginFigure(new Point(left, y), isFilled: true);
                drawing.LineTo(new Point(right, y));
                drawing.LineTo(new Point(right, y + map.CellDepth));
                drawing.LineTo(new Point(left, y + map.CellDepth));
                drawing.EndFigure(isClosed: true);
            }
        }
        return geometry;
    }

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

            foreach (var corners in PolygonClip.Rings(obstacle))
            for (int index = 0; index < corners.Length; index++)
            {
                var start = corners[index] - (Vector)center;
                var end = corners[(index + 1) % corners.Length] - (Vector)center;
                var shadow = ClipBehindEdge(clipBounds, start, end);
                if (shadow.Count < 3) continue;

                drawing.BeginFigure(center + (Vector)shadow[0], isFilled: true);
                for (int vertex = 1; vertex < shadow.Count; vertex++)
                    drawing.LineTo(center + (Vector)shadow[vertex]);
                drawing.EndFigure(isClosed: true);
                hasShadows = true;
            }
        }
        return hasShadows ? geometry : null;
    }

    // Тень ребра лежит между лучами к его вершинам и за самим ребром относительно радара.
    /// <summary>Оставляет точки между лучами к концам ребра и за ребром относительно радара.</summary>
    private static IReadOnlyList<Point> ClipBehindEdge(Point[] bounds, Point start, Point end)
    {
        var rayStart = (Vector)start;
        var rayEnd = (Vector)end;
        int orientation = Math.Sign(Vector.Cross(rayStart, rayEnd));
        if (orientation == 0) return [];

        var polygon = PolygonClip.HalfPlane(bounds, point => orientation * Vector.Cross(rayStart, (Vector)point));
        polygon = PolygonClip.HalfPlane(polygon, point => orientation * Vector.Cross((Vector)point, rayEnd));
        return PolygonClip.HalfPlane(polygon, point => -orientation * Vector.Cross(end - start, point - start));
    }

}
