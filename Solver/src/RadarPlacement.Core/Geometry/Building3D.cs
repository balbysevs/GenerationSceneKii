namespace RadarPlacement.Core.Geometry;

/// <summary>Прямоугольное здание с горизонтальной крышей.</summary>
public sealed record Building3D
{
    /// <summary>Прямоугольное основание здания.</summary>
    public Rectangle2D Footprint { get; }
    /// <summary>Абсолютная отметка основания.</summary>
    public double BaseElevation { get; }
    /// <summary>Высота здания.</summary>
    public double Height { get; }
    /// <summary>Абсолютная отметка крыши.</summary>
    public double RoofElevation => BaseElevation + Height;

    /// <summary>Проверяет основание и положительную конечную высоту здания.</summary>
    public Building3D(Rectangle2D footprint, double baseElevation, double height)
    {
        ArgumentNullException.ThrowIfNull(footprint);
        if (!double.IsFinite(baseElevation) || !double.IsFinite(height) || height <= 0 ||
            !double.IsFinite(baseElevation + height) || baseElevation + height <= baseElevation)
            throw new ArgumentException("Здание должно иметь конечные отметки и положительную высоту.");
        Footprint = footprint;
        BaseElevation = baseElevation;
        Height = height;
    }

    /// <summary>Проверяет принадлежность точки объёму здания, включая поверхность.</summary>
    public bool Contains(Point3D point) =>
        Footprint.Contains(point.Horizontal) && point.Z >= BaseElevation && point.Z <= RoofElevation;
}
