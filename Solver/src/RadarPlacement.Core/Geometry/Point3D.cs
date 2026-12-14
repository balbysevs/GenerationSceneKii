namespace RadarPlacement.Core.Geometry;

/// <summary>Неизменяемые координаты в метрах, Z направлен вверх.</summary>
public readonly record struct Point3D
{
    /// <summary>Координата X.</summary>
    public double X { get; }
    /// <summary>Координата Y.</summary>
    public double Y { get; }
    /// <summary>Абсолютная отметка Z.</summary>
    public double Z { get; }
    /// <summary>Проекция на горизонтальную плоскость.</summary>
    public Point2D Horizontal => new(X, Y);

    /// <summary>Создаёт точку с конечными координатами.</summary>
    public Point3D(double x, double y, double z)
    {
        if (!double.IsFinite(x) || !double.IsFinite(y) || !double.IsFinite(z))
            throw new ArgumentException("Координаты должны быть конечными.");
        X = x;
        Y = y;
        Z = z;
    }

    /// <summary>Возвращает пространственное расстояние, избегая переполнения квадратов.</summary>
    public double DistanceTo(Point3D other) => double.Hypot(double.Hypot(X - other.X, Y - other.Y), Z - other.Z);
}
