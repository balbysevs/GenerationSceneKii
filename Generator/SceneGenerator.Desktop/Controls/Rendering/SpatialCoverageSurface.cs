using System;
using System.Collections.Generic;
using System.Numerics;
using RadarPlacement.Core.Geometry;
using RadarPlacement.Core.Results;

namespace SceneGenerator.Desktop.Controls.Rendering;

internal sealed class SpatialCoverageSurface
{
    private const int MaxAxis = 112;
    private const int MaxCells = 180_000;

    private static readonly (int First, int Last)[] CubeEdges =
    [
        (0, 1), (2, 3), (4, 5), (6, 7),
        (0, 2), (1, 3), (4, 6), (5, 7),
        (0, 4), (1, 5), (2, 6), (3, 7)
    ];

    private static readonly Vector3[] Corners =
    [
        new(0, 0, 0), new(1, 0, 0), new(0, 1, 0), new(1, 1, 0),
        new(0, 0, 1), new(1, 0, 1), new(0, 1, 1), new(1, 1, 1)
    ];

    internal Point3D Origin { get; }
    internal double UpperElevation { get; }
    internal Vector3[] Vertices { get; }
    internal Vector3[] Normals { get; }
    internal Triangle[] Triangles { get; }

    private SpatialCoverageSurface(Point3D origin, double upperElevation, Vector3[] vertices, Vector3[] normals, Triangle[] triangles)
    {
        Origin = origin;
        UpperElevation = upperElevation;
        Vertices = vertices;
        Normals = normals;
        Triangles = triangles;
    }

    internal static SpatialCoverageSurface FromTriangles(Point3D origin, Vector3[] vertices, Triangle[] faces)
    {
        double upperElevation = origin.Z;
        foreach (Vector3 vertex in vertices)
            upperElevation = Math.Max(upperElevation, origin.Z + vertex.Z);
        return new SpatialCoverageSurface(origin, upperElevation, vertices, CalculateNormals(vertices, faces), faces);
    }

    /// <summary>Строит полусферы дальности для открытого неба или поверхность расчётной сетки для ограниченной сцены.</summary>
    internal static SpatialCoverageSurface Create(RadarPlacementResult3D result, int radarIndex = -1)
    {
        var bounds = result.Scene.Bounds;
        var origin = new Point3D(bounds.MinX, bounds.MinY, result.Scene.GroundElevation);
        var coverage = result.Coverage;
        if (coverage.IsUnbounded) return CreateRangeDomes(result.Radars, origin, radarIndex);
        if (coverage.CoveredCellCount == 0) return new SpatialCoverageSurface(origin, origin.Z, [], [], []);

        var (columns, rows, layers) = MeshResolution(coverage);
        var indices = radarIndex >= 0 && radarIndex < result.Radars.Count
            ? coverage.CoveredIndices(radarIndex) : coverage.CoveredIndices();
        var density = BuildDensity(coverage, indices, columns, rows, layers, out float threshold);
        if (threshold == 0) return new SpatialCoverageSurface(origin, origin.Z, [], [], []);
        var extent = new Vector3((float)bounds.Width, (float)bounds.Height, (float)(coverage.SampledUpperElevation - result.Scene.GroundElevation));
        return FromField(origin, extent, columns, rows, layers, density, threshold);
    }

    /// <summary>Строит визуальные полусферы с центрами на земле под выбранными радарами.</summary>
    private static SpatialCoverageSurface CreateRangeDomes(IReadOnlyList<PlacedRadar3D> radars, Point3D origin, int radarIndex)
    {
        const int slices = 96;
        const int rings = 32;
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var triangles = new List<Triangle>();
        double top = origin.Z;
        bool singleRadar = radarIndex >= 0 && radarIndex < radars.Count;
        int first = singleRadar ? radarIndex : 0;
        int end = singleRadar ? radarIndex + 1 : radars.Count;

        for (int radar = first; radar < end; radar++)
        {
            var placement = radars[radar];
            var center = new Vector3((float)(placement.Position.X - origin.X), (float)(placement.Position.Y - origin.Y), 0);
            float radius = (float)placement.Radius;
            int start = vertices.Count;
            int apex = start + rings * slices;
            top = Math.Max(top, origin.Z + placement.Radius);

            for (int ring = 0; ring < rings; ring++)
            {
                var (z, horizontal) = MathF.SinCos(ring * MathF.PI / (2 * rings));
                for (int slice = 0; slice < slices; slice++)
                {
                    var (y, x) = MathF.SinCos(slice * MathF.Tau / slices);
                    var normal = new Vector3(horizontal * x, horizontal * y, z);
                    vertices.Add(center + radius * normal);
                    normals.Add(normal);

                    int a = start + ring * slices + slice;
                    int b = start + ring * slices + (slice + 1) % slices;
                    if (ring + 1 == rings) triangles.Add(new Triangle(a, b, apex));
                    else
                    {
                        triangles.Add(new Triangle(a, b, a + slices));
                        triangles.Add(new Triangle(b, b + slices, a + slices));
                    }
                }
            }
            vertices.Add(center + radius * Vector3.UnitZ);
            normals.Add(Vector3.UnitZ);
        }

        return new SpatialCoverageSurface(origin, top, vertices.ToArray(), normals.ToArray(), triangles.ToArray());
    }

    /// <summary>Извлекает замкнутую поверхность заданного уровня из поля плотности с пустой рамкой по краям.</summary>
    internal static SpatialCoverageSurface FromField(Point3D origin, Vector3 extent,
        int columns, int rows, int layers, float[] density, float threshold)
    {
        int width = columns + 2, height = rows + 2, depth = layers + 2;
        int plane = width * height;
        var nodes = new int[density.Length];
        Array.Fill(nodes, -1);
        int[] offsets = [0, 1, width, width + 1, plane, plane + 1, plane + width, plane + width + 1];
        var vertices = new List<Vector3>();
        var triangles = new List<Triangle>();
        Span<float> samples = stackalloc float[8];

        // В каждом кубе, который пересекает границу покрытия, располагаем одну вершину.
        // Пустая рамка вокруг поля замыкает поверхность у границ сцены.
        for (int z = 0; z < depth - 1; z++)
        for (int y = 0; y < height - 1; y++)
        for (int x = 0; x < width - 1; x++)
        {
            int index = z * plane + y * width + x;
            int inside = 0;
            for (int corner = 0; corner < samples.Length; corner++)
            {
                samples[corner] = density[index + offsets[corner]];
                if (samples[corner] >= threshold) inside |= 1 << corner;
            }
            if (inside is 0 or 255) continue;

            Vector3 center = EdgeCenter(samples, threshold);
            nodes[index] = vertices.Count;
            vertices.Add(new Vector3(x - .5f, y - .5f, z - .5f) + center);
            bool firstInside = (inside & 1) != 0;

            // Четыре куба вокруг пересекаемого ребра образуют грань. Порядок
            // обхода даёт внешние нормали независимо от направления ребра.
            if (y > 0 && z > 0 && firstInside != ((inside & 2) != 0))
                AddFace(triangles, nodes, index, width, plane, firstInside);
            if (x > 0 && z > 0 && firstInside != ((inside & 4) != 0))
                AddFace(triangles, nodes, index, plane, 1, firstInside);
            if (x > 0 && y > 0 && firstInside != ((inside & 16) != 0))
                AddFace(triangles, nodes, index, 1, width, firstInside);
        }

        Vector3[] positions = vertices.ToArray();
        Triangle[] faces = triangles.ToArray();
        // Положительный и отрицательный шаги чередуются, чтобы сгладить ступеньки
        // на силуэте без заметного сжатия поверхности.
        Relax(positions, faces, [.45f, -.47f, .45f, -.47f]);
        var size = new Vector3(columns, rows, layers);
        var step = extent / size;
        for (int index = 0; index < positions.Length; index++)
            positions[index] = Vector3.Clamp(positions[index], Vector3.Zero, size) * step;

        return FromTriangles(origin, positions, faces);
    }

    /// <summary>Подбирает разрешение сетки отрисовки по исходной сетке покрытия.</summary>
    private static (int Columns, int Rows, int Layers) MeshResolution(CoverageMap3D coverage)
    {
        int columns = coverage.Columns, rows = coverage.Rows, layers = coverage.Layers;
        while (Math.Max(columns, Math.Max(rows, layers)) > MaxAxis || (long)columns * rows * layers > MaxCells)
        {
            if (columns >= rows && columns >= layers) columns = (columns + 1) / 2;
            else if (rows >= layers) rows = (rows + 1) / 2;
            else layers = (layers + 1) / 2;
        }
        return (columns, rows, layers);
    }

    /// <summary>Вычисляет долю покрытых ячеек в каждом блоке укрупнённой сетки и подбирает порог поверхности.</summary>
    private static float[] BuildDensity(CoverageMap3D coverage, IEnumerable<int> indices, int columns, int rows, int layers, out float threshold)
    {
        int width = columns + 2, plane = width * (rows + 2);
        var density = new float[plane * (layers + 2)];
        foreach (int index in indices)
        {
            int x = (int)((long)(index % coverage.Columns) * columns / coverage.Columns) + 1;
            int y = (int)((long)(index / coverage.Columns % coverage.Rows) * rows / coverage.Rows) + 1;
            int z = (int)((long)(index / coverage.Columns / coverage.Rows) * layers / coverage.Layers) + 1;
            density[z * plane + y * width + x]++;
        }

        float maximum = 0;
        for (int z = 0; z < layers; z++)
        for (int y = 0; y < rows; y++)
        for (int x = 0; x < columns; x++)
        {
            int index = (z + 1) * plane + (y + 1) * width + x + 1;
            int count = BinSize(coverage.Columns, columns, x) * BinSize(coverage.Rows, rows, y)
                * BinSize(coverage.Layers, layers, z);
            density[index] /= count;
            maximum = Math.Max(maximum, density[index]);
        }
        // Узкий объём может занимать только доли укрупнённых ячеек.
        threshold = Math.Min(.5f, maximum * .75f);
        return density;
    }

    /// <summary>Возвращает число исходных отсчётов, попавших в один блок по заданной оси.</summary>
    private static int BinSize(int source, int bins, int index) =>
        (int)(((long)(index + 1) * source + bins - 1) / bins - ((long)index * source + bins - 1) / bins);

    /// <summary>Усредняет точки пересечения порога плотности с рёбрами куба.</summary>
    private static Vector3 EdgeCenter(ReadOnlySpan<float> samples, float threshold)
    {
        var total = Vector3.Zero;
        int intersections = 0;
        foreach (var (first, last) in CubeEdges)
        {
            float a = samples[first], b = samples[last];
            if ((a >= threshold) == (b >= threshold)) continue;
            total += Vector3.Lerp(Corners[first], Corners[last], (threshold - a) / (b - a));
            intersections++;
        }
        return total / intersections;
    }

    /// <summary>Соединяет вершины четырёх соседних кубов двумя треугольниками с согласованным обходом.</summary>
    private static void AddFace(List<Triangle> triangles, int[] nodes, int index, int u, int v, bool outward)
    {
        int a = nodes[index], b = nodes[index - u], c = nodes[index - u - v], d = nodes[index - v];
        if (a < 0 || b < 0 || c < 0 || d < 0) return;
        if (!outward) (b, d) = (d, b);
        triangles.Add(new Triangle(a, b, c));
        triangles.Add(new Triangle(a, c, d));
    }

    /// <summary>Сглаживает сетку по соседним вершинам с заданными коэффициентами проходов.</summary>
    private static void Relax(Vector3[] vectors, Triangle[] faces, ReadOnlySpan<float> factors)
    {
        var sums = new Vector3[vectors.Length];
        var counts = new int[vectors.Length];
        foreach (float factor in factors)
        {
            Array.Clear(sums);
            Array.Clear(counts);
            foreach (var (a, b, c) in faces)
            {
                sums[a] += vectors[b] + vectors[c];
                sums[b] += vectors[c] + vectors[a];
                sums[c] += vectors[a] + vectors[b];
                counts[a] += 2;
                counts[b] += 2;
                counts[c] += 2;
            }
            for (int index = 0; index < vectors.Length; index++)
                if (counts[index] > 0) vectors[index] += factor * (sums[index] / counts[index] - vectors[index]);
        }
    }

    /// <summary>Накапливает нормали прилегающих треугольников для освещения каждой вершины.</summary>
    private static Vector3[] CalculateNormals(Vector3[] positions, Triangle[] faces)
    {
        var normals = new Vector3[positions.Length];
        foreach (var (a, b, c) in faces)
        {
            var normal = Vector3.Cross(positions[b] - positions[a], positions[c] - positions[a]);
            normals[a] += normal;
            normals[b] += normal;
            normals[c] += normal;
        }
        Normalize(normals);
        Relax(normals, faces, [.65f, .65f, .65f]);
        Normalize(normals);
        return normals;
    }

    private static void Normalize(Vector3[] normals)
    {
        for (int index = 0; index < normals.Length; index++)
            normals[index] = normals[index].LengthSquared() > 0 ? Vector3.Normalize(normals[index]) : Vector3.UnitZ;
    }

    internal readonly record struct Triangle(int A, int B, int C);
}
