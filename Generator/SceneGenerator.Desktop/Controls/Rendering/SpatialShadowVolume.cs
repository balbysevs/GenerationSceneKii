using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using RadarPlacement.Core.Geometry;
using RadarPlacement.Core.Results;
using Vector3 = System.Numerics.Vector3;

namespace SceneGenerator.Desktop.Controls.Rendering;

internal static class SpatialShadowVolume
{
    // Радиус ограничивает видимую часть клина. Для сетки используем вписанный многоугольник.
    private const int RangeSides = 32;

    public static SpatialCoverageSurface? Create(RadarPlacementResult3D result, int radarIndex)
    {
        var vertices = new List<Vector3>();
        var triangles = new List<SpatialCoverageSurface.Triangle>();
        var scene = result.Scene;
        Rectangle2D bounds = scene.Bounds;
        var origin = new Point3D(bounds.MinX, bounds.MinY, scene.GroundElevation);
        var radars = radarIndex >= 0 && radarIndex < result.Radars.Count
            ? new[] { result.Radars[radarIndex] } : result.Radars.AsEnumerable();

        foreach (var radar in radars.Distinct())
        {
            foreach (var wedge in SpatialRadioShadows.CreateWedges(scene, radar))
            {
                IReadOnlyList<Point> polygon = wedge.FootprintAt(wedge.Ground);
                polygon = PolygonClip.HalfPlane(polygon, p => p.X - bounds.MinX);
                polygon = PolygonClip.HalfPlane(polygon, p => bounds.MaxX - p.X);
                polygon = PolygonClip.HalfPlane(polygon, p => p.Y - bounds.MinY);
                polygon = PolygonClip.HalfPlane(polygon, p => bounds.MaxY - p.Y);
                polygon = ClipToRange(polygon, radar, wedge.Ground, wedge.Roof);
                if (polygon.Count < 3) continue;

                int first = vertices.Count;
                foreach (Point point in polygon)
                {
                    double top = Math.Min(result.Coverage.SampledUpperElevation, wedge.UpperElevationAt(point));
                    vertices.Add(new Vector3((float)(point.X - origin.X), (float)(point.Y - origin.Y), (float)(top - origin.Z)));
                    vertices.Add(new Vector3((float)(point.X - origin.X), (float)(point.Y - origin.Y), 0));
                }

                for (int i = 1; i < polygon.Count - 1; i++)
                    triangles.Add(new SpatialCoverageSurface.Triangle(first, first + 2 * i, first + 2 * (i + 1)));
                for (int i = 0; i < polygon.Count; i++)
                {
                    int a = first + 2 * i;
                    int b = first + 2 * ((i + 1) % polygon.Count);
                    triangles.Add(new SpatialCoverageSurface.Triangle(a, a + 1, b));
                    triangles.Add(new SpatialCoverageSurface.Triangle(a + 1, b + 1, b));
                }
            }
        }

        return triangles.Count == 0 ? null : SpatialCoverageSurface.FromTriangles(origin, vertices.ToArray(), triangles.ToArray());
    }

    private static IReadOnlyList<Point> ClipToRange(IReadOnlyList<Point> polygon, PlacedRadar3D radar, double ground, double roof)
    {
        var center = new Point(radar.Position.X, radar.Position.Y);
        double vertical = Math.Max(Math.Abs(ground - radar.Position.Z), Math.Abs(roof - radar.Position.Z));
        if (vertical >= radar.Radius) return Array.Empty<Point>();
        double radius = Math.Sqrt((radar.Radius - vertical) * (radar.Radius + vertical));
        double inset = radius * Math.Cos(Math.PI / RangeSides);
        if (polygon.All(point => ((Vector)(point - center)).Length <= inset)) return polygon;

        for (int side = 0; side < RangeSides && polygon.Count >= 3; side++)
        {
            double angle = 2 * Math.PI * side / RangeSides;
            double x = Math.Cos(angle);
            double y = Math.Sin(angle);
            polygon = PolygonClip.HalfPlane(polygon, p => inset - x * (p.X - center.X) - y * (p.Y - center.Y));
        }
        return polygon;
    }
}
