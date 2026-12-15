using System.Text.Json;
using RadarPlacement.Core.Geometry;
using RadarPlacement.Serialization.Internal;

namespace RadarPlacement.Serialization;

/// <summary>Читает границы сцены и проверяет контуры каждого здания.</summary>
internal static class SceneGeometryJson2D
{
    internal static Footprint2D ReadFootprint(JsonElement geometry, string path)
    {
        var footprint = JsonInput.Object(geometry, "footprint", path);
        path += ".footprint";
        static Point2D[] Ring(JsonElement array, string name) =>
            JsonInput.Kind(array, JsonValueKind.Array, name).EnumerateArray().Select((p, i) =>
                new Point2D(JsonInput.Number(p, "x", $"{name}[{i}]"), JsonInput.Number(p, "y", $"{name}[{i}]"))).ToArray();
        var outer = Ring(JsonInput.Array(footprint, "outer", path), path + ".outer");
        var holes = JsonInput.Array(footprint, "holes", path).EnumerateArray()
            .Select((h, i) => Ring(h, $"{path}.holes[{i}]")).ToArray();
        try { return Footprint2D.FromRings(outer, holes); }
        catch (ArgumentException error)
        {
            throw new RadarJsonException(path + (holes.Length > 0 ? ".holes" : ".outer"), error.Message, error);
        }
    }

    private static Point2D ReadPoint3DAs2D(JsonElement point, string path)
    {
        JsonInput.Zero(point, "z", path);
        return new(JsonInput.Number(point, "x", path), JsonInput.Number(point, "y", path));
    }

    private static Rectangle2D CreateRectangle(double minX, double minY, double maxX, double maxY, string path)
    {
        try { return new(minX, minY, maxX, maxY); }
        catch (ArgumentException exception) { throw new RadarJsonException(path, exception.Message, exception); }
    }

    internal static Rectangle2D ReadBounds(JsonElement root)
    {
        var boundsJson = JsonInput.Object(root, "bounds", "$");
        var min = ReadPoint3DAs2D(JsonInput.Object(boundsJson, "min", "$.bounds"), "$.bounds.min");
        var max = ReadPoint3DAs2D(JsonInput.Object(boundsJson, "max", "$.bounds"), "$.bounds.max");
        return CreateRectangle(min.X, min.Y, max.X, max.Y, "$.bounds");
    }
}
