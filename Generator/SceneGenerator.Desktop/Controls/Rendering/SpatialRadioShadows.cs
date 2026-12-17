using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Media;
using RadarPlacement.Core.Geometry;
using RadarPlacement.Core.Models;
using RadarPlacement.Core.Results;

namespace SceneGenerator.Desktop.Controls.Rendering;

internal static class SpatialRadioShadows
{
    // Склон опускается на один метр за пять метров по земле.
    private const double RunPerMeter = 5;

    public static Geometry? Create(Scene3D scene, IReadOnlyList<PlacedRadar3D> radars, double elevation)
    {
        Geometry? shaded = null;
        Geometry? visible = null;
        foreach (var radar in radars.Distinct())
        {
            double radius = SliceRadius(radar, elevation);
            if (radius <= 0) continue;

            var center = radar.Position;
            var disk = new EllipseGeometry(new Rect(center.X - radius, center.Y - radius, 2 * radius, 2 * radius));
            var polygons = CreateWedges(scene, radar)
                .Select(wedge => wedge.FootprintAt(elevation))
                .Where(points => points.Count >= 3).ToArray();
            if (polygons.Length == 0)
            {
                visible = Join(visible, disk);
                continue;
            }

            var mask = new StreamGeometry();
            using (var drawing = mask.Open())
            {
                drawing.SetFillRule(FillRule.NonZero);
                foreach (var polygon in polygons)
                {
                    drawing.BeginFigure(polygon[0], isFilled: true);
                    for (int i = 1; i < polygon.Count; i++) drawing.LineTo(polygon[i]);
                    drawing.EndFigure(isClosed: true);
                }
            }

            shaded = Join(shaded, new CombinedGeometry(GeometryCombineMode.Intersect, disk, mask));
            visible = Join(visible, new CombinedGeometry(GeometryCombineMode.Exclude, disk, mask));
        }
        if (shaded is null || visible is null) return null;

        var hidden = new CombinedGeometry(GeometryCombineMode.Exclude, shaded, visible);
        var clipped = new CombinedGeometry(GeometryCombineMode.Intersect, hidden, new RectangleGeometry(ToRect(scene.Bounds)));
        var buildings = new GeometryGroup { FillRule = FillRule.NonZero };
        foreach (var building in scene.Obstacles.Concat(scene.Roofs))
            if (elevation >= building.BaseElevation && elevation <= building.RoofElevation)
            {
                var outline = new StreamGeometry();
                using var path = outline.Open();
                path.SetFillRule(FillRule.EvenOdd);
                foreach (var ring in PolygonClip.Rings(building.Footprint))
                {
                    path.BeginFigure(ring[0], true);
                    for (int i = 1; i < ring.Length; i++) path.LineTo(ring[i]);
                    path.EndFigure(true);
                }
                buildings.Children.Add(outline);
            }
        return buildings.Children.Count == 0 ? clipped : new CombinedGeometry(GeometryCombineMode.Exclude, clipped, buildings);
    }

    internal static IEnumerable<ShadowWedge> CreateWedges(Scene3D scene, PlacedRadar3D radar)
    {
        var origin = new Point(radar.Position.X, radar.Position.Y);
        foreach (var obstacle in scene.Obstacles)
        {
            var bounds = obstacle.Footprint;
            var nearest = new Point(Math.Clamp(origin.X, bounds.MinX, bounds.MaxX), Math.Clamp(origin.Y, bounds.MinY, bounds.MaxY));
            if (((Vector)(nearest - origin)).Length >= radar.Radius) continue;
            Vector direction = new Point(bounds.Center.X, bounds.Center.Y) - origin;
            double length = direction.Length;
            if (length == 0) continue;
            direction /= length;

            foreach (var corners in PolygonClip.Rings(bounds))
            for (int i = 0; i < corners.Length; i++)
            {
                Point start = corners[i];
                Point end = corners[(i + 1) % corners.Length];
                // При обходе против часовой стрелки наружная нормаль направлена вправо от ребра.
                if (Vector.Cross(end - start, direction) >= 0) continue;
                yield return new ShadowWedge(start, end, direction, scene.GroundElevation, obstacle.RoofElevation);
            }
        }
    }

    private static double SliceRadius(PlacedRadar3D radar, double elevation)
    {
        double vertical = Math.Abs(elevation - radar.Position.Z);
        return vertical >= radar.Radius ? 0 : Math.Sqrt((radar.Radius - vertical) * (radar.Radius + vertical));
    }

    private static Geometry Join(Geometry? first, Geometry second) => first is null
        ? second : new CombinedGeometry(GeometryCombineMode.Union, first, second);

    private static Rect ToRect(Footprint2D bounds) => new(bounds.MinX, bounds.MinY, bounds.Width, bounds.Height);

    internal readonly record struct ShadowWedge(Point Start, Point End, Vector Direction, double Ground, double Roof)
    {
        public IReadOnlyList<Point> FootprintAt(double elevation)
        {
            if (elevation < Ground || elevation >= Roof) return Array.Empty<Point>();
            Vector offset = Direction * ((Roof - elevation) * RunPerMeter);
            return new[] { End, Start, Start + offset, End + offset };
        }

        public double UpperElevationAt(Point point)
        {
            // Продвижение вдоль склона измеряем от самого ребра, включая диагональные помехи.
            Vector edge = End - Start;
            double distance = Vector.Cross(edge, point - Start) / Vector.Cross(edge, Direction);
            return Math.Clamp(Roof - distance / RunPerMeter, Ground, Roof);
        }
    }
}
