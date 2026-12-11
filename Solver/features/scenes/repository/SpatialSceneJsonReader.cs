using System.Text.Json;
using RadarPlacement.Core.Geometry;
using RadarPlacement.Core.Spatial;
using RadarPlacement.Serialization.Internal;

namespace RadarPlacement.Serialization;

public sealed record SpatialSceneDocument(SpatialScene Scene, string KiiId, JsonElement OriginalJson);

/// <summary>Читает сцены генератора с прямоугольными 3D-зданиями.</summary>
public sealed class SpatialSceneJsonReader
{
    public SpatialSceneDocument Parse(string json, bool openSky = false, JsonReadLimits? limits = null)
        => ParseDocument(StrictJsonDocument.Parse(json, limits), openSky);

    internal SpatialSceneDocument ParseDocument(JsonElement root, bool openSky)
    {
        JsonInput.Kind(root, JsonValueKind.Object, "$");
        if (root.TryGetProperty("radars", out _) || root.TryGetProperty("solver", out _))
            throw new RadarJsonException("$", "Для расчёта нужна исходная сцена генератора.");
        JsonInput.Expect(root, "schemaVersion", "1.0", "$");
        JsonInput.Expect(root, "mode", "3D", "$");
        JsonInput.String(root, "sceneId", "$");
        SceneContract2D.ValidateCoordinates(root);
        SceneContract2D.ValidateSource(root);
        SceneContract2D.ValidateObservationArea(root);

        var bounds = JsonInput.Object(root, "bounds", "$");
        var min = JsonInput.Object(bounds, "min", "$.bounds");
        var max = JsonInput.Object(bounds, "max", "$.bounds");
        double ground = JsonInput.Number(min, "z", "$.bounds.min");
        double? ceiling = max.TryGetProperty("z", out var z) && z.ValueKind != JsonValueKind.Null
            ? JsonInput.Number(max, "z", "$.bounds.max") : null;
        var terrain = JsonInput.Object(root, "terrain", "$");
        JsonInput.Expect(terrain, "type", "flat", "$.terrain");
        if (ground != JsonInput.Number(terrain, "elevation", "$.terrain"))
            throw new RadarJsonException("$.terrain.elevation", "Отметка земли должна совпадать с нижней границей сцены.");

        try
        {
            var footprint = new Rectangle2D(JsonInput.Number(min, "x", "$.bounds.min"), JsonInput.Number(min, "y", "$.bounds.min"),
                JsonInput.Number(max, "x", "$.bounds.max"), JsonInput.Number(max, "y", "$.bounds.max"));
            var (kii, id, obstacles) = ReadBuildings(root);
            SceneContract2D.ValidatePlacement(root, id);
            return new(new SpatialScene(footprint, ground, openSky ? null : ceiling, kii, obstacles), id, root);
        }
        catch (ArgumentException error)
        {
            throw new RadarJsonException("$", error.Message, error);
        }
    }

    private static (SpatialBuilding Kii, string KiiId, SpatialBuilding[] Obstacles) ReadBuildings(JsonElement root)
    {
        var objects = JsonInput.Array(root, "objects", "$");
        if (objects.GetArrayLength() == 0) throw new RadarJsonException("$.objects", "Сцена должна содержать один КИИ.");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var (kii, kiiId) = ReadBuilding(objects[0], 0, ids);
        var obstacles = new SpatialBuilding[objects.GetArrayLength() - 1];
        for (int index = 0; index < obstacles.Length; index++)
            (obstacles[index], _) = ReadBuilding(objects[index + 1], index + 1, ids);
        return (kii, kiiId, obstacles);
    }

    private static (SpatialBuilding Building, string Id) ReadBuilding(JsonElement item, int index, HashSet<string> ids)
    {
        string path = $"$.objects[{index}]";
        string id = JsonInput.String(item, "id", path);
        if (!ids.Add(id)) throw new RadarJsonException(path + ".id", "Идентификаторы объектов должны быть уникальны.");
        JsonInput.Expect(item, "type", index == 0 ? "kii" : "obstacle", path);
        var geometry = JsonInput.Object(item, "geometry", path);
        string geometryPath = path + ".geometry";
        JsonInput.Expect(geometry, "type", "polygonPrism", geometryPath);
        double bottom = JsonInput.Number(geometry, "baseElevation", geometryPath);
        double height = JsonInput.Number(geometry, "height", geometryPath);
        try
        {
            return (new SpatialBuilding(SceneGeometryJson2D.ReadFootprint(geometry, geometryPath), bottom, bottom + height), id);
        }
        catch (ArgumentException error)
        {
            throw new RadarJsonException(geometryPath, error.Message, error);
        }
    }
}
