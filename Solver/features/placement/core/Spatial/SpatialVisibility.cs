using RadarPlacement.Core.Geometry;

namespace RadarPlacement.Core.Spatial;

/// <summary>Проверяет перекрытие прямой видимости зданиями.</summary>
public static class SpatialVisibility
{
    /// <summary>Проверяет, перекрывает ли здание отрезок от радара до точки.</summary>
    public static bool BlocksSegment(SpatialBuilding building, SpatialPoint start, SpatialPoint target) =>
        BlocksSegment(building, start, target.X - start.X, target.Y - start.Y, target.Z - start.Z);

    internal static bool BlocksSegment(SpatialBuilding building, SpatialPoint start, double dx, double dy, double dz)
    {
        double enter = 0, exit = 1;
        var bounds = building.Footprint;
        return Visibility2D.ClipAxis(start.X, dx, bounds.MinX, bounds.MaxX, ref enter, ref exit) &&
            Visibility2D.ClipAxis(start.Y, dy, bounds.MinY, bounds.MaxY, ref enter, ref exit) &&
            Visibility2D.ClipAxis(start.Z, dz, building.Bottom, building.Roof, ref enter, ref exit) &&
            bounds.Blocks(start.X, start.Y, dx, dy, enter, exit);
    }
}
