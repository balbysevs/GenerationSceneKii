using RadarPlacement.Core.Geometry;
using RadarPlacement.Core.Models;

namespace RadarPlacement.Core.Spatial;

/// <summary>Точка в локальной системе координат сцены, в метрах.</summary>
public readonly record struct SpatialPoint(double X, double Y, double Z);

/// <summary>Здание с многоугольным основанием и плоской крышей.</summary>
public sealed class SpatialBuilding
{
    /// <summary>Горизонтальные границы здания.</summary>
    public Footprint2D Footprint { get; }
    /// <summary>Отметка основания здания, в метрах.</summary>
    public double Bottom { get; }
    /// <summary>Отметка крыши здания, в метрах.</summary>
    public double Roof { get; }

    /// <summary>Создаёт здание с положительной высотой.</summary>
    public SpatialBuilding(Footprint2D footprint, double bottom, double roof)
    {
        ArgumentNullException.ThrowIfNull(footprint);
        if (!double.IsFinite(bottom) || !double.IsFinite(roof) || roof <= bottom)
            throw new ArgumentException("Высота здания должна быть положительной и конечной.");
        Footprint = footprint;
        Bottom = bottom;
        Roof = roof;
    }

    internal bool Contains(SpatialPoint point) => point.Z >= Bottom && point.Z <= Roof &&
        Footprint.Contains(new Point2D(point.X, point.Y));
}

/// <summary>Объём сцены с несколькими возможными КИИ. Отсутствие потолка означает неограниченную высоту.</summary>
public sealed class SpatialScene
{
    /// <summary>Горизонтальные границы наблюдаемой территории.</summary>
    public Rectangle2D Bounds { get; }
    /// <summary>Отметка плоского рельефа.</summary>
    public double Ground { get; }
    /// <summary>Верхняя граница наблюдения, если она задана.</summary>
    public double? Ceiling { get; }
    /// <summary>Здание, на крыше которого размещаются радары.</summary>
    public SpatialBuilding Kii => Roofs[0];
    /// <summary>Все здания для установки радаров.</summary>
    public IReadOnlyList<SpatialBuilding> Roofs { get; }
    /// <summary>Препятствия, перекрывающие прямую видимость.</summary>
    public IReadOnlyList<SpatialBuilding> Obstacles { get; }

    /// <summary>Проверяет границы, отметки и отсутствие пересечений оснований.</summary>
    public SpatialScene(Rectangle2D bounds, double ground, double? ceiling, SpatialBuilding kii,
        IEnumerable<SpatialBuilding> obstacles, IEnumerable<SpatialBuilding>? additionalRoofs = null)
    {
        ArgumentNullException.ThrowIfNull(kii);
        ArgumentNullException.ThrowIfNull(obstacles);
        if (!double.IsFinite(ground) || (ceiling is double top && (!double.IsFinite(top) || top <= ground)))
            throw new ArgumentException("Верхняя граница сцены должна находиться выше земли.");
        var buildings = obstacles.ToArray();
        var roofs = (additionalRoofs ?? []).Prepend(kii).ToArray();
        if (buildings.Concat(roofs).Any(building => building is null)) throw new ArgumentException("Помеха отсутствует.");
        _ = new Scene2D(bounds, kii.Footprint, buildings.Select(b => b.Footprint), roofs.Skip(1).Select(b => b.Footprint));
        if (buildings.Concat(roofs).Any(building => building.Bottom < ground || building.Roof > ceiling))
            throw new ArgumentException("Здания должны находиться внутри объёма сцены.");

        Bounds = bounds;
        Ground = ground;
        Ceiling = ceiling;
        Roofs = Array.AsReadOnly(roofs);
        Obstacles = Array.AsReadOnly(buildings);
    }

    /// <summary>Проверяет, что точка находится вне объёмов всех зданий.</summary>
    public bool IsFree(SpatialPoint point)
    {
        foreach (var roof in Roofs)
            if (roof.Contains(point)) return false;
        foreach (var building in Obstacles)
            if (building.Contains(point)) return false;
        return true;
    }
}
