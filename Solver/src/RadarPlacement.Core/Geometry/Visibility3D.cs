using RadarPlacement.Core.Models;

namespace RadarPlacement.Core.Geometry;

/// <summary>Сферический обзор и пересечение луча с непрозрачными зданиями.</summary>
public static class Visibility3D
{
    /// <summary>Проверяет свободную цель, радиус и прямую видимость с учётом высот помех.</summary>
    public static bool CanObserve(Scene3D scene, Point3D radar, Point3D target, double radius)
    {
        ArgumentNullException.ThrowIfNull(scene);
        if (!double.IsFinite(radius) || radius <= 0) throw new ArgumentOutOfRangeException(nameof(radius));
        return scene.IsObservable(target) && IsVisibleUnchecked(scene, radar, target, radius);
    }

    /// <summary>Проверяет дальность и луч для уже проверенного свободного центра ячейки.</summary>
    internal static bool IsVisibleUnchecked(Scene3D scene, Point3D radar, Point3D target, double radius)
    {
        if (radar.DistanceTo(target) > radius) return false;
        return !scene.Index.Blocks(radar, target);
    }
    /// <summary>Проверяет прямую видимость для уже проверенной свободной цели в пределах радиуса.</summary>
    public static bool HasLineOfSight(Scene3D scene, Point3D radar, Point3D target)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(radar);
        ArgumentNullException.ThrowIfNull(target);
        return !scene.Index.Blocks(radar, target);
    }
    /// <summary>Пересекает интервал отрезка с тремя полосами здания. Касание после начала закрывает луч.</summary>
    public static bool BlocksSegment(Building3D building, Point3D start, Point3D end)
    {
        // Точка луча: start + t * (end - start), где t от 0 до 1.
        // Каждая ось ограничивает интервал t, на котором луч находится внутри здания.
        // Непустое пересечение трёх интервалов означает препятствие между радаром и целью.
        double enter = 0;
        double exit = 1;
        var footprint = building.Footprint;
        return Clip(start.X, end.X - start.X, footprint.MinX, footprint.MaxX, ref enter, ref exit) &&
            Clip(start.Y, end.Y - start.Y, footprint.MinY, footprint.MaxY, ref enter, ref exit) &&
            Clip(start.Z, end.Z - start.Z, building.BaseElevation, building.RoofElevation, ref enter, ref exit) &&
            footprint.Blocks(start.X, start.Y, end.X - start.X, end.Y - start.Y, enter, exit);
    }

    /// <summary>Сужает допустимый интервал параметра отрезка по одной координате.</summary>
    private static bool Clip(double start, double direction, double min, double max, ref double enter, ref double exit)
    {
        // Параллельный граням луч либо целиком лежит в этой полосе, либо не пересекает её.
        if (direction == 0) return start >= min && start <= max;
        double first = (min - start) / direction;
        double last = (max - start) / direction;
        if (first > last) (first, last) = (last, first);
        enter = Math.Max(enter, first);
        exit = Math.Min(exit, last);
        return enter <= exit;
    }
}
