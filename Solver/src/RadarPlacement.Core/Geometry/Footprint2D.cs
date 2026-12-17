using ScenePoint = SceneGenerator.Core.Geometry.Point2D;
using Polygon = SceneGenerator.Core.Geometry.Polygon2D;

namespace RadarPlacement.Core.Geometry;

/// <summary>Основание здания. Габариты служат для быстрого отсева перед проверкой контуров.</summary>
public record Footprint2D
{
    /// <summary>Идентификатор здания в исходной сцене.</summary>
    public string? ObjectId { get; init; }
    /// <summary>Точный контур для непрямоугольных зданий.</summary>
    public Polygon? Polygon { get; }
    /// <summary>Левая граница.</summary>
    public double MinX { get; }
    /// <summary>Нижняя граница.</summary>
    public double MinY { get; }
    /// <summary>Правая граница.</summary>
    public double MaxX { get; }
    /// <summary>Верхняя граница.</summary>
    public double MaxY { get; }
    /// <summary>Габарит по X.</summary>
    public double Width => MaxX - MinX;
    /// <summary>Габарит по Y.</summary>
    public double Height => MaxY - MinY;
    /// <summary>Площадь без дворов.</summary>
    public double Area => Polygon?.Area ?? Width * Height;
    /// <summary>Внутренняя точка крыши по правилам генератора.</summary>
    public Point2D Center => Polygon?.GetCenterPoint() is { } p
        ? new(p.X, p.Y) : new(MinX + Width / 2, MinY + Height / 2);

    /// <summary>Создаёт прямоугольное основание.</summary>
    public Footprint2D(double minX, double minY, double maxX, double maxY)
    {
        double area = (maxX - minX) * (maxY - minY);
        if (minX >= maxX || minY >= maxY || !double.IsFinite(area) || area <= 0)
            throw new ArgumentException("Основание должно иметь положительные конечные размеры и площадь.");
        (MinX, MinY, MaxX, MaxY) = (minX, minY, maxX, maxY);
    }

    /// <summary>Создаёт основание с проверкой контуров той же моделью, что и в генераторе.</summary>
    public static Footprint2D FromRings(IEnumerable<Point2D> outer, IEnumerable<IEnumerable<Point2D>> holes)
    {
        static IEnumerable<ScenePoint> Convert(IEnumerable<Point2D> ring) => ring.Select(p => new ScenePoint(p.X, p.Y));
        var polygon = new Polygon(Convert(outer), holes.Select(Convert));
        if (polygon.Outer.Count == 4 && polygon.Holes.Count == 0 &&
            polygon.Outer.All(p => (p.X == polygon.MinX || p.X == polygon.MaxX) &&
                                   (p.Y == polygon.MinY || p.Y == polygon.MaxY)))
            return new Rectangle2D(polygon.MinX, polygon.MinY, polygon.MaxX, polygon.MaxY);
        return new Footprint2D(polygon);
    }

    private Footprint2D(Polygon polygon) : this(polygon.MinX, polygon.MinY, polygon.MaxX, polygon.MaxY)
        => Polygon = polygon;

    /// <summary>Проверяет заполненную область вместе с границами.</summary>
    public bool Contains(Point2D point) =>
        point.X >= MinX && point.X <= MaxX && point.Y >= MinY && point.Y <= MaxY &&
        (Polygon is null || Polygon.Contains(new(point.X, point.Y)));

    private Polygon AsPolygon() => Polygon ?? new Polygon(new ScenePoint[] { new(MinX, MinY), new(MaxX, MinY),
        new(MaxX, MaxY), new(MinX, MaxY) });

    /// <summary>Проверяет пересечение по площади, разрешая касания.</summary>
    public bool OverlapsInterior(Footprint2D other) =>
        MinX < other.MaxX && MaxX > other.MinX && MinY < other.MaxY && MaxY > other.MinY &&
        ((Polygon is null && other.Polygon is null) || AsPolygon().Intersects(other.AsPolygon()));

    // После отсечения по габаритам и высоте проверяем конец интервала и все пересечения
    // с границами. Изолированное касание в исходной точке луча не закрывает обзор.
    internal bool Blocks(double x, double y, double dx, double dy, double enter, double exit)
    {
        if (exit <= 0) return false;
        if (Polygon is null) return true;
        if (Crosses(Polygon.Outer)) return true;
        foreach (var hole in Polygon.Holes)
            if (Crosses(hole)) return true;
        return Polygon.Contains(new(x + exit * dx, y + exit * dy));

        bool Crosses(IReadOnlyList<ScenePoint> ring)
        {
            var a = ring[^1];
            foreach (var b in ring)
            {
                double ex = b.X - a.X, ey = b.Y - a.Y;
                double ax = a.X - x, ay = a.Y - y;
                double det = dx * ey - dy * ex;
                double cross = ax * dy - ay * dx;
                if (det != 0)
                {
                    double t = (ax * ey - ay * ex) / det, u = cross / det;
                    if (t > 0 && t >= enter && t <= exit && u >= 0 && u <= 1) return true;
                }
                else if (cross == 0 && (dx != 0 || dy != 0))
                {
                    bool useX = Math.Abs(dx) >= Math.Abs(dy);
                    double t1 = useX ? ax / dx : ay / dy;
                    double t2 = useX ? (b.X - x) / dx : (b.Y - y) / dy;
                    if (Math.Max(t1, t2) > 0 && Math.Max(t1, t2) >= enter && Math.Min(t1, t2) <= exit) return true;
                }
                a = b;
            }
            return false;
        }
    }
}
