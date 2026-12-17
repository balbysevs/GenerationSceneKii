using System;
using System.Linq;
using System.Collections.Generic;
using Avalonia;

namespace SceneGenerator.Desktop.Controls.Rendering;

internal static class PolygonClip
{
    /// <summary>Отсекает вершины с отрицательным расстоянием до границы и добавляет точки пересечения рёбер.</summary>
    public static List<Point> HalfPlane(IReadOnlyList<Point> polygon, Func<Point, double> signedDistance)
    {
        var clipped = new List<Point>();
        if (polygon.Count == 0) return clipped;

        Point previous = polygon[^1];
        double previousDistance = signedDistance(previous);
        foreach (Point current in polygon)
        {
            double distance = signedDistance(current);
            if ((previousDistance < 0) != (distance < 0))
            {
                double fraction = previousDistance / (previousDistance - distance);
                clipped.Add(previous + fraction * (current - previous));
            }
            if (distance >= 0) clipped.Add(current);
            previous = current;
            previousDistance = distance;
        }
        return clipped;
    }

    internal static IEnumerable<Point[]> Rings(RadarPlacement.Core.Geometry.Footprint2D footprint)
    {
        if (footprint.Polygon is not { } polygon)
        {
            yield return RectangleCorners(footprint.MinX, footprint.MinY, footprint.MaxX, footprint.MaxY);
            yield break;
        }
        foreach (var ring in polygon.Holes.Prepend(polygon.Outer))
            yield return ring.Select(p => new Point(p.X, p.Y)).ToArray();
    }

    public static Point[] RectangleCorners(double minX, double minY, double maxX, double maxY) =>
        [new(minX, minY), new(maxX, minY), new(maxX, maxY), new(minX, maxY)];
}
