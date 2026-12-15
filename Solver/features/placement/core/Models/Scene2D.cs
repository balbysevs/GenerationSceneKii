using RadarPlacement.Core.Geometry;

namespace RadarPlacement.Core.Models;

/// <summary>План сцены с одной или несколькими площадками размещения.</summary>
public sealed class Scene2D
{
    /// <summary>Границы наблюдаемой территории.</summary>
    public Rectangle2D Bounds { get; }
    /// <summary>Первый КИИ для совместимости со сценами версии 1.0.</summary>
    public Footprint2D CriticalInfrastructure => Roofs[0];
    /// <summary>Все разрешённые крыши в порядке сцены.</summary>
    public IReadOnlyList<Footprint2D> Roofs { get; }
    /// <summary>Непрозрачные помехи.</summary>
    public IReadOnlyList<Footprint2D> Obstacles { get; }

    /// <summary>Проверяет границы и отсутствие пересечений заполненных областей.</summary>
    public Scene2D(Rectangle2D bounds, Footprint2D criticalInfrastructure,
        IEnumerable<Footprint2D>? obstacles = null, IEnumerable<Footprint2D>? additionalRoofs = null)
    {
        ArgumentNullException.ThrowIfNull(bounds);
        ArgumentNullException.ThrowIfNull(criticalInfrastructure);
        var roofs = (additionalRoofs ?? []).Prepend(criticalInfrastructure).ToArray();
        var copy = (obstacles ?? []).ToArray();
        var all = roofs.Concat(copy).ToArray();
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] is null || !bounds.Contains(all[i]))
                throw new ArgumentException($"Здание {i} отсутствует или выходит за границы сцены.");
            for (int j = 0; j < i; j++)
                if (all[i].OverlapsInterior(all[j]))
                    throw new ArgumentException($"Здания {j} и {i} пересекаются.");
        }
        Bounds = bounds;
        Roofs = Array.AsReadOnly(roofs);
        Obstacles = Array.AsReadOnly(copy);
    }

    /// <summary>Исключает основания всех зданий, оставляя дворы свободными.</summary>
    public bool IsObservable(Point2D point) => Bounds.Contains(point) &&
        !Roofs.Any(roof => roof.Contains(point)) && !Obstacles.Any(obstacle => obstacle.Contains(point));
}
