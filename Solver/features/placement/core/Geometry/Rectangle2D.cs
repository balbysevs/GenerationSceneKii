namespace RadarPlacement.Core.Geometry;

/// <summary>Прямоугольные границы сцены или осевое основание здания.</summary>
public sealed record Rectangle2D : Footprint2D
{
    /// <summary>Создаёт прямоугольник по координатам противоположных углов.</summary>
    public Rectangle2D(double minX, double minY, double maxX, double maxY) : base(minX, minY, maxX, maxY) { }

    /// <summary>Проверяет полное включение основания.</summary>
    public bool Contains(Footprint2D other) =>
        other.MinX >= MinX && other.MaxX <= MaxX && other.MinY >= MinY && other.MaxY <= MaxY;
}
