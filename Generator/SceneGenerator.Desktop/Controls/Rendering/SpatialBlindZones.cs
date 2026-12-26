using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using RadarPlacement.Core.Geometry;
using RadarPlacement.Core.Results;

namespace SceneGenerator.Desktop.Controls.Rendering;

/// <summary>Свободные точки в радиусе хотя бы одного радара, которых не видит ни один радар.</summary>
internal sealed class SpatialBlindZones
{
    private readonly RadarPlacementResult3D _result;
    private readonly double[] _x, _y, _z;
    private readonly Lazy<SpatialCoverageSurface?> _surface;

    internal SpatialCoverageSurface? Surface => _surface.Value;
    internal double UpperElevation => Surface?.UpperElevation ?? _result.Scene.GroundElevation;

    internal SpatialBlindZones(RadarPlacementResult3D result)
    {
        _result = result;
        _surface = new(CreateSurface);
        var map = result.Coverage;
        var bounds = map.Bounds;
        // Сохраняем центры сетки решателя. На грубых сетках добавляем пробы между ними
        // и у земли, иначе первый слой высотой 400 м пропустит тени низких зданий.
        int factor = Math.Max(map.Columns, map.Rows) < 80 &&
            (long)map.Columns * map.Rows * map.Layers < 25000 ? 3 : 1;
        _x = Samples(bounds.MinX, bounds.MaxX, map.Columns * factor);
        _y = Samples(bounds.MinY, bounds.MaxY, map.Rows * factor);
        var heights = new List<double>(Samples(map.LowerElevation, map.SampledUpperElevation, map.Layers));
        for (double h = 2; h < map.CellHeight / 2 && h < 256 && (long)_x.Length * _y.Length < 100000; h *= 2)
            heights.Add(map.LowerElevation + h);
        heights.Sort();
        _z = heights.ToArray();
    }

    private static double[] Samples(double lower, double upper, int count)
    {
        var values = new double[count + 2];
        values[0] = lower;
        values[^1] = upper;
        for (int i = 0; i < count; i++)
            values[i + 1] = lower + (upper - lower) * ((i + .5) / count);
        return values;
    }

    internal bool IsBlind(Point3D point)
    {
        bool inRange = false;
        var radars = _result.Radars;
        for (int i = 0; i < radars.Count; i++)
        {
            var radar = radars[i];
            var pos = radar.Position;
            // Сначала отсекаем по квадрату расстояния без Sqrt, чтобы не обходить дерево зданий вне радиуса.
            double dx = point.X - pos.X, dy = point.Y - pos.Y, dz = point.Z - pos.Z;
            if (dx * dx + dy * dy + dz * dz > radar.Radius * radar.Radius) continue;
            if (!inRange)
            {
                inRange = true;
                if (!_result.Scene.IsObservable(point)) return false;
            }
            // Цель уже проверена на свободное пространство и дальность, проверяем только луч.
            if (Visibility3D.HasLineOfSight(_result.Scene, pos, point)) return false;
        }
        return inRange;
    }

    // Проверяем точки вдоль луча камеры от передней грани до задней или до
    // ближайшего здания. У передней грани шаг меньше из-за погрешности сетки.
    internal float? FindBlindDepth(SceneProjection3D projection, Avalonia.Point screen, float front, float back)
    {
        if (Blocked(front)) return front;
        if (back >= front) return null;

        ReadOnlySpan<double> fractions = [.001, .01, .05, .125, .25, .375, .5, .625, .75, .875, 1];
        foreach (double fraction in fractions)
        {
            float depth = (float)(front + ((double)back - front) * fraction);
            if (Blocked(depth)) return depth;
        }
        return null;

        bool Blocked(float depth)
        {
            var p = projection.Unproject(screen, depth);
            return IsBlind(new(p.X, p.Y, Math.Max(projection.GroundZ, p.Z)));
        }
    }

    internal string DescribePoint(Point3D point)
    {
        var radars = _result.Radars;
        if (!_result.Scene.IsObservable(point)) return "Поверхность здания";
        int inRange = radars.Count(radar => point.DistanceTo(radar.Position) <= radar.Radius);
        if (inRange == 0) return "Вне дальности всех радаров";
        int visible = radars.Count(radar => Visibility3D.CanObserve(_result.Scene, radar.Position, point, radar.Radius));
        if (radars.Count == 1) return visible == 0 ? "Радиотень" : "Точку видит радар";
        if (visible == 0) return inRange == radars.Count ? "Общая тень" :
            $"Общая тень · в радиусе {inRange} из {radars.Count} радаров";
        return visible == 1 ? $"Точку видит 1 из {radars.Count} радаров" : $"Точку видят {visible} из {radars.Count} радаров";
    }

    // Уточняем границу со стороны тени. Внутренность грани проверяется при отрисовке.
    private Point3D Boundary(Point3D inside, Point3D outside)
    {
        for (int i = 0; i < 8; i++)
        {
            var middle = MeshPoint(new((inside.X + outside.X) / 2, (inside.Y + outside.Y) / 2,
                (inside.Z + outside.Z) / 2));
            if (IsBlind(middle)) inside = middle;
            else outside = middle;
        }
        return inside;
    }

    // Вершины рендерера хранятся в float относительно начала сцены. Округляем
    // до проверки лучей, иначе точка на самом краю может оказаться видимой.
    private Point3D MeshPoint(Point3D p) => new(_x[0] + (float)(p.X - _x[0]),
        _y[0] + (float)(p.Y - _y[0]), _z[0] + (float)(p.Z - _z[0]));

    private SpatialCoverageSurface? CreateSurface()
    {
        if (_result.Radars.Count == 0) return null;
        var origin = new Point3D(_x[0], _y[0], _z[0]);
        // Пустая рамка замыкает поверхность на земле и границах сцены.
        int width = _x.Length + 2, plane = width * (_y.Length + 2);
        var blind = new bool[plane * (_z.Length + 2)];
        var limits = new ParallelOptions { MaxDegreeOfParallelism = Math.Min(4, Environment.ProcessorCount) };
        Parallel.For(0, _z.Length * _y.Length, limits, row =>
        {
            int z = row / _y.Length, y = row % _y.Length;
            int start = (z + 1) * plane + (y + 1) * width + 1;
            for (int x = 0; x < _x.Length; x++)
                blind[start + x] = IsBlind(Position(start + x));
        });
        if (!blind.Contains(true)) return null;

        var triangles = new List<SpatialCoverageSurface.Triangle>();
        var edges = new Dictionary<(int Inside, int Outside), int>();
        // Делим куб на шесть тетраэдров вдоль общей диагонали. На каждой грани
        // соседние кубы используют одни и те же рёбра и вершины без щелей.
        int[] ring = [1, width + 1, width, width + plane, plane, plane + 1];
        for (int z = 0; z <= _z.Length; z++)
        for (int y = 0; y <= _y.Length; y++)
        for (int x = 0; x <= _x.Length; x++)
        {
            int a = z * plane + y * width + x, d = a + plane + width + 1;
            for (int i = 0; i < ring.Length; i++)
            {
                int b = a + ring[i], c = a + ring[(i + 1) % ring.Length];
                if (blind[a] == blind[b] && blind[a] == blind[c] && blind[a] == blind[d]) continue;
                AddSection(a, b, c, d);
            }
        }
        var vertices = new Vector3[edges.Count];
        Parallel.ForEach(edges, limits, edge =>
        {
            var (inside, outside) = edge.Key;
            Point3D p = Position(inside);
            int x = outside % width, y = outside % plane / width, z = outside / plane;
            if (x > 0 && x <= _x.Length && y > 0 && y <= _y.Length && z > 0 && z <= _z.Length)
                p = Boundary(p, Position(outside));
            vertices[edge.Value] = new((float)(p.X - origin.X), (float)(p.Y - origin.Y), (float)(p.Z - origin.Z));
        });
        triangles.RemoveAll(t => vertices[t.A] == vertices[t.B] || vertices[t.A] == vertices[t.C] ||
            vertices[t.B] == vertices[t.C]);
        return triangles.Count == 0 ? null : SpatialCoverageSurface.FromTriangles(origin, vertices, triangles.ToArray());

        void AddSection(int a, int b, int c, int d)
        {
            // Одна вершина по одну сторону границы даёт треугольник, две — четырёхугольник.
            if (blind[a] == blind[b]) (b, c, d) = blind[a] != blind[c] ? (c, d, b) : (d, b, c);
            if (!blind[a]) (a, b, c, d) = (b, a, d, c);
            int ab = Edge(a, b);
            if (!blind[c] && !blind[d]) triangles.Add(new(ab, Edge(a, c), Edge(a, d)));
            else if (blind[c] && blind[d]) triangles.Add(new(ab, Edge(c, b), Edge(d, b)));
            else if (blind[c])
            {
                int ad = Edge(a, d), cb = Edge(c, b), cd = Edge(c, d);
                triangles.Add(new(ab, cb, ad));
                triangles.Add(new(cb, cd, ad));
            }
            else
            {
                int ac = Edge(a, c), db = Edge(d, b), dc = Edge(d, c);
                triangles.Add(new(ab, ac, db));
                triangles.Add(new(db, ac, dc));
            }
        }

        int Edge(int inside, int outside)
        {
            if (edges.TryGetValue((inside, outside), out int index)) return index;
            index = edges.Count;
            edges.Add((inside, outside), index);
            return index;
        }

        Point3D Position(int i) => MeshPoint(new(_x[i % width - 1], _y[i % plane / width - 1], _z[i / plane - 1]));
    }
}
