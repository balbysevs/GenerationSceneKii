using RadarPlacement.Core.Geometry;

namespace RadarPlacement.Core.Models;

/// <summary>Один прямоугольный КИИ и помехи на плоской земле. Null сверху означает бесконечное небо.</summary>
public sealed class Scene3D
{
    private Scene3D? _openSky;
    /// <summary>Горизонтальная область наблюдения.</summary>
    public Rectangle2D Bounds { get; }
    /// <summary>Отметка земли и нижняя граница наблюдаемого объёма.</summary>
    public double GroundElevation { get; }
    /// <summary>Верхняя граница наблюдения, null для бесконечной высоты.</summary>
    public double? UpperElevation { get; }
    /// <summary>КИИ с доступным периметром крыши и её центром.</summary>
    public Building3D CriticalInfrastructure { get; }
    /// <summary>Непрозрачные здания.</summary>
    public IReadOnlyList<Building3D> Obstacles { get; }

    /// <summary>Проверяет здания и границы, копируя список помех.</summary>
    public Scene3D(Rectangle2D bounds, Building3D criticalInfrastructure,
        IEnumerable<Building3D>? obstacles = null, double groundElevation = 0, double? upperElevation = null)
    {
        ArgumentNullException.ThrowIfNull(bounds);
        ArgumentNullException.ThrowIfNull(criticalInfrastructure);
        if (!double.IsFinite(groundElevation) || upperElevation is double top &&
            (!double.IsFinite(top) || top <= groundElevation || !double.IsFinite(top - groundElevation)))
            throw new ArgumentException("Некорректные вертикальные границы сцены.");
        Building3D[] copy = (obstacles ?? Array.Empty<Building3D>()).ToArray();
        // Проверки оснований переиспользуют правила 2D, в том числе касания и пересечения.
        var footprints = new Rectangle2D[copy.Length];
        for (int i = 0; i < copy.Length; i++)
        {
            Building3D obstacle = copy[i] ?? throw new ArgumentException("Помеха отсутствует.");
            footprints[i] = obstacle.Footprint;
        }
        _ = new Scene2D(bounds, criticalInfrastructure.Footprint, footprints);

        ValidateBuildingElevation(criticalInfrastructure, groundElevation, upperElevation);
        foreach (Building3D building in copy)
            ValidateBuildingElevation(building, groundElevation, upperElevation);

        Bounds = bounds;
        CriticalInfrastructure = criticalInfrastructure;
        Obstacles = Array.AsReadOnly(copy);
        GroundElevation = groundElevation;
        UpperElevation = upperElevation;
    }

    private Scene3D(Scene3D source)
    {
        Bounds = source.Bounds;
        GroundElevation = source.GroundElevation;
        CriticalInfrastructure = source.CriticalInfrastructure;
        Obstacles = source.Obstacles;
    }

    /// <summary>Возвращает ту же геометрию со снятой верхней границей наблюдения.</summary>
    public Scene3D WithOpenSky() => UpperElevation is null
        ? this
        : LazyInitializer.EnsureInitialized(ref _openSky, () => new Scene3D(this));

    private static void ValidateBuildingElevation(Building3D building, double ground, double? ceiling)
    {
        if (building.BaseElevation != ground)
            throw new ArgumentException("В этой модели все здания стоят на общей плоской земле.");
        if (ceiling.HasValue && building.RoofElevation > ceiling.Value)
            throw new ArgumentException("Здание выходит за верхнюю границу сцены.");
    }

    /// <summary>Проверяет свободный воздух, включая воздух над крышами. Объёмы зданий исключены.</summary>
    public bool IsObservable(Point3D point)
    {
        if (!Bounds.Contains(point.Horizontal) || point.Z < GroundElevation || point.Z > UpperElevation ||
            CriticalInfrastructure.Contains(point)) return false;
        for (int i = 0; i < Obstacles.Count; i++)
            if (Obstacles[i].Contains(point)) return false;
        return true;
    }
}
