using System;
using System.Collections.Generic;
using System.Linq;
using Vector3 = System.Numerics.Vector3;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using RadarPlacement.Core.Spatial;

namespace SceneGenerator.Desktop.Controls.Rendering;

internal static class SpatialShadowVolume
{
    private const int MaxSamples = 420_000;

    /// <summary>Строит сетку объёмной радиотени из нескольких горизонтальных срезов в пределах сцены и радиуса радаров.</summary>
    public static SpatialCoverageSurface? Create(SpatialPlacementResult result, CancellationToken token, int radarIndex = -1)
    {
        var scene = result.Scene;
        var domain = new ShadowBounds(scene.Bounds.MinX, scene.Bounds.MinY, scene.Ground,
            scene.Bounds.MaxX, scene.Bounds.MaxY, result.Coverage.UpperLimit);
        var selection = radarIndex >= 0 && radarIndex < result.Radars.Count
            ? new[] { result.Radars[radarIndex] } : result.Radars.AsEnumerable();
        var radars = selection.Distinct().Select(radar => BuildCasters(radar, scene.Obstacles, domain)).ToArray();
        var regions = radars.SelectMany(radar => radar.Casters).Select(caster => caster.Bounds).ToArray();
        if (regions.Length == 0) return null;

        // Подбираем сетку для возможного объёма тени. Если радары выше зданий,
        // вертикальные отсчёты распределяются от земли до крыш, даже при открытом небе.
        var bounds = regions.Aggregate(ShadowBounds.Union);
        double width = bounds.MaxX - bounds.MinX, depth = bounds.MaxY - bounds.MinY, height = bounds.MaxZ - bounds.MinZ;
        int columns = Math.Clamp((int)Math.Min(192, Math.Ceiling(width / 24)), 1, 192);
        int rows = Math.Clamp((int)Math.Min(192, Math.Ceiling(depth / 24)), 1, 192);
        int layers = Math.Clamp((int)Math.Min(48, Math.Ceiling(height / 6)), 4, 48);
        double reduction = Math.Sqrt((double)columns * rows * layers / MaxSamples);
        if (reduction > 1)
        {
            columns = Math.Max(1, (int)(columns / reduction));
            rows = Math.Max(1, (int)(rows / reduction));
        }

        int stride = columns + 2, plane = stride * (rows + 2);
        var density = new float[plane * (layers + 2)];
        double dx = width / columns, dy = depth / rows, dz = height / layers;
        Parallel.For(0, layers, new ParallelOptions
        {
            CancellationToken = token,
            MaxDegreeOfParallelism = Math.Min(4, Environment.ProcessorCount)
        }, layer =>
        {
            double centerZ = bounds.MinZ + (layer + .5) * dz;
            var grid = new SliceGrid(columns, rows, bounds.MinX, bounds.MinY, dx, dy, (layer + 1) * plane, stride);
            foreach (double offset in new[] { -.38, 0, .34 })
            {
                double z = centerZ + offset * dz;
                foreach (var (radar, casters) in radars)
                {
                    double heightOffset = Math.Abs(z - radar.Position.Z);
                    if (heightOffset >= radar.Radius) continue;
                    double radius = Math.Sqrt((radar.Radius - heightOffset) * (radar.Radius + heightOffset));
                    var clip = PolygonClip.RectangleCorners(-radius, -radius, radius, radius);
                    var shift = new Vector(radar.Position.X, radar.Position.Y);
                    foreach (var (obstacle, region) in casters)
                    {
                        token.ThrowIfCancellationRequested();
                        if (z < region.MinZ || z > region.MaxZ) continue;
                        var projection = SpatialRadioShadows.ProjectObstacle(clip, obstacle, radar.Position, z);
                        if (projection.Count < 3) continue;
                        var polygon = projection.Select(point => point + shift).ToArray();
                        SampleProjection(scene, radars, density, grid, polygon, z, centerZ, token);
                    }
                }
            }
        });
        if (!density.Any(value => value >= .5f)) return null;
        return SpatialCoverageSurface.FromField(new SpatialPoint(bounds.MinX, bounds.MinY, bounds.MinZ),
            new Vector3((float)width, (float)depth, (float)height), columns, rows, layers, density, .5f, token);
    }

    /// <summary>Отмечает ячейки, где проекция препятствия скрывает центр ячейки или часть её площади.</summary>
    private static void SampleProjection(SpatialScene scene, RadarCasters[] radars, float[] density,
        SliceGrid grid, Point[] polygon, double z, double centerZ, CancellationToken token)
    {
        int firstRow = grid.Row(polygon.Min(point => point.Y));
        int lastRow = grid.Row(polygon.Max(point => point.Y));
        for (int row = firstRow; row <= lastRow; row++)
        {
            token.ThrowIfCancellationRequested();
            double bottom = grid.MinY + row * grid.Dy;
            var strip = PolygonClip.HalfPlane(polygon, point => point.Y - bottom);
            strip = PolygonClip.HalfPlane(strip, point => bottom + grid.Dy - point.Y);
            if (strip.Count < 3) continue;
            int firstColumn = grid.Column(strip.Min(point => point.X));
            int lastColumn = grid.Column(strip.Max(point => point.X));
            for (int col = firstColumn; col <= lastColumn; col++)
            {
                int index = grid.Offset + (row + 1) * grid.Stride + col + 1;
                if (density[index] >= 1) continue;
                double left = grid.MinX + col * grid.Dx;
                if (z == centerZ && IsShadowed(scene, radars, new SpatialPoint(left + grid.Dx / 2, bottom + grid.Dy / 2, z)))
                {
                    density[index] = 1;
                    continue;
                }
                if (density[index] >= .6f) continue;
                var tile = PolygonClip.HalfPlane(strip, point => point.X - left);
                tile = PolygonClip.HalfPlane(tile, point => left + grid.Dx - point.X);
                if (tile.Count >= 3 && SampleInsideTile(scene, radars, tile, z)) density[index] = .6f;
            }
        }
    }

    /// <summary>Проверяет центр и точки у края пересечения проекции с ячейкой, чтобы уловить узкие тени.</summary>
    private static bool SampleInsideTile(SpatialScene scene, RadarCasters[] radars, IReadOnlyList<Point> polygon, double z)
    {
        var center = new Point(polygon.Average(point => point.X), polygon.Average(point => point.Y));
        if (IsShadowed(scene, radars, new SpatialPoint(center.X, center.Y, z))) return true;
        foreach (var edgePoint in polygon)
        {
            Point probe = center + .8 * (edgePoint - center);
            if (IsShadowed(scene, radars, new SpatialPoint(probe.X, probe.Y, z))) return true;
        }
        return false;
    }

    private readonly record struct SliceGrid(int Columns, int Rows, double MinX, double MinY, double Dx, double Dy,
        int Offset, int Stride)
    {
        public int Column(double x) => Math.Clamp((int)Math.Floor((x - MinX) / Dx), 0, Columns - 1);
        public int Row(double y) => Math.Clamp((int)Math.Floor((y - MinY) / Dy), 0, Rows - 1);
    }

    /// <summary>Проверяет, что точка вне зданий находится в радиусе хотя бы одного радара и скрыта от всех радаров в радиусе.</summary>
    private static bool IsShadowed(SpatialScene scene, RadarCasters[] radars, SpatialPoint point)
    {
        bool inRange = false;
        foreach (var (radar, casters) in radars)
        {
            var start = radar.Position;
            double dx = point.X - start.X, dy = point.Y - start.Y, dz = point.Z - start.Z;
            if (dx * dx + dy * dy + dz * dz > radar.Radius * radar.Radius) continue;
            inRange = true;
            bool blocked = false;
            foreach (var (obstacle, region) in casters)
            {
                if (!region.Contains(point) || !SpatialVisibility.BlocksSegment(obstacle, start, point)) continue;
                blocked = true;
                break;
            }
            if (!blocked) return false;
        }
        return inRange && scene.IsFree(point);
    }

    /// <summary>Отбрасывает препятствия вне радиуса и вычисляет границы возможной тени для остальных.</summary>
    private static RadarCasters BuildCasters(SpatialRadar radar, IReadOnlyList<SpatialBuilding> obstacles, ShadowBounds domain)
    {
        var casters = new List<Caster>();
        var start = radar.Position;
        double radius = radar.Radius;
        var sphere = new ShadowBounds(start.X - radius, start.Y - radius, start.Z - radius,
            start.X + radius, start.Y + radius, start.Z + radius);
        foreach (var obstacle in obstacles)
        {
            var footprint = obstacle.Footprint;
            double dx = Math.Clamp(start.X, footprint.MinX, footprint.MaxX) - start.X;
            double dy = Math.Clamp(start.Y, footprint.MinY, footprint.MaxY) - start.Y;
            double dz = Math.Clamp(start.Z, obstacle.Bottom, obstacle.Roof) - start.Z;
            if (dx * dx + dy * dy + dz * dz >= radius * radius) continue;

            var bounds = ShadowBounds.Intersect(domain, new ShadowBounds(
                start.X <= footprint.MinX ? footprint.MinX : sphere.MinX,
                start.Y <= footprint.MinY ? footprint.MinY : sphere.MinY,
                start.Z <= obstacle.Bottom ? obstacle.Bottom : sphere.MinZ,
                start.X >= footprint.MaxX ? footprint.MaxX : sphere.MaxX,
                start.Y >= footprint.MaxY ? footprint.MaxY : sphere.MaxY,
                start.Z >= obstacle.Roof ? obstacle.Roof : sphere.MaxZ));
            if (bounds.HasVolume) casters.Add(new Caster(obstacle, bounds));
        }
        return new RadarCasters(radar, casters.ToArray());
    }

    private sealed record RadarCasters(SpatialRadar Radar, Caster[] Casters);
    private readonly record struct Caster(SpatialBuilding Obstacle, ShadowBounds Bounds);

    private readonly record struct ShadowBounds(double MinX, double MinY, double MinZ, double MaxX, double MaxY, double MaxZ)
    {
        public bool HasVolume => MaxX > MinX && MaxY > MinY && MaxZ > MinZ;

        public bool Contains(SpatialPoint point) => point.X >= MinX && point.X <= MaxX &&
            point.Y >= MinY && point.Y <= MaxY && point.Z >= MinZ && point.Z <= MaxZ;

        public static ShadowBounds Intersect(ShadowBounds a, ShadowBounds b) => new(
            Math.Max(a.MinX, b.MinX), Math.Max(a.MinY, b.MinY), Math.Max(a.MinZ, b.MinZ),
            Math.Min(a.MaxX, b.MaxX), Math.Min(a.MaxY, b.MaxY), Math.Min(a.MaxZ, b.MaxZ));

        public static ShadowBounds Union(ShadowBounds a, ShadowBounds b) => new(
            Math.Min(a.MinX, b.MinX), Math.Min(a.MinY, b.MinY), Math.Min(a.MinZ, b.MinZ),
            Math.Max(a.MaxX, b.MaxX), Math.Max(a.MaxY, b.MaxY), Math.Max(a.MaxZ, b.MaxZ));
    }
}
