using RadarPlacement.Core.Geometry;

namespace RadarPlacement.Core.Models;

/// <summary>КИИ и помехи на плоской земле. Null сверху означает бесконечное небо.</summary>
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
    public Building3D CriticalInfrastructure => Roofs[0];
    /// <summary>Крыши КИИ в порядке входной сцены.</summary>
    public IReadOnlyList<Building3D> Roofs { get; }
    internal BuildingIndex Index { get; }
    private readonly Building3D[] _buildings;
    /// <summary>Непрозрачные здания.</summary>
    public IReadOnlyList<Building3D> Obstacles { get; }

    /// <summary>Проверяет здания и границы, копируя список помех.</summary>
    public Scene3D(Rectangle2D bounds, Building3D criticalInfrastructure,
        IEnumerable<Building3D>? obstacles = null, double groundElevation = 0, double? upperElevation = null,
        IEnumerable<Building3D>? additionalRoofs = null)
    {
        ArgumentNullException.ThrowIfNull(bounds);
        ArgumentNullException.ThrowIfNull(criticalInfrastructure);
        if (!double.IsFinite(groundElevation) || upperElevation is double top &&
            (!double.IsFinite(top) || top <= groundElevation || !double.IsFinite(top - groundElevation)))
            throw new ArgumentException("Некорректные вертикальные границы сцены.");
        Building3D[] copy = (obstacles ?? Array.Empty<Building3D>()).ToArray();
        var roofs = (additionalRoofs ?? Array.Empty<Building3D>()).Prepend(criticalInfrastructure).ToArray();
        var all = roofs.Concat(copy).ToArray();
        foreach (var building in all)
        {
            ArgumentNullException.ThrowIfNull(building);
            ValidateBuildingElevation(building, groundElevation, upperElevation);
        }
        Index = new Scene2D(bounds, criticalInfrastructure.Footprint, copy.Select(o => o.Footprint),
            roofs.Skip(1).Select(o => o.Footprint)).Index;
        _buildings = all;
        Bounds = bounds;
        Roofs = Array.AsReadOnly(roofs);
        Obstacles = Array.AsReadOnly(copy);
        GroundElevation = groundElevation;
        UpperElevation = upperElevation;
    }

    private Scene3D(Scene3D source)
    {
        Bounds = source.Bounds;
        GroundElevation = source.GroundElevation;
        Roofs = source.Roofs;
        Index = source.Index;
        _buildings = source._buildings;
        Obstacles = source.Obstacles;
    }

    /// <summary>Возвращает ту же геометрию со снятой верхней границей наблюдения.</summary>
    public Scene3D WithOpenSky() => UpperElevation is null
        ? this
        : LazyInitializer.EnsureInitialized(ref _openSky, () => new Scene3D(this));

    private static void ValidateBuildingElevation(Building3D building, double ground, double? ceiling)
    {
        if (building.BaseElevation < ground)
            throw new ArgumentException("Основание здания ниже отметки земли.");
        if (ceiling.HasValue && building.RoofElevation > ceiling.Value)
            throw new ArgumentException("Здание выходит за верхнюю границу сцены.");
    }

    /// <summary>Проверяет свободный воздух, включая воздух над крышами. Объёмы зданий исключены.</summary>
    public bool IsObservable(Point3D point)
    {
        if (!Bounds.Contains(point.Horizontal) || point.Z < GroundElevation || point.Z > UpperElevation ||
            Index.Contains(point.Horizontal, point.Z, _buildings)) return false;
        return true;
    }
}
