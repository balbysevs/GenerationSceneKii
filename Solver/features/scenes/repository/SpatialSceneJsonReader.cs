using System.Text.Json;
using RadarPlacement.Core.Geometry;
using RadarPlacement.Core.Spatial;
using RadarPlacement.Serialization.Internal;

namespace RadarPlacement.Serialization;

public sealed record SpatialSceneDocument(SpatialScene Scene, string KiiId, JsonElement OriginalJson);

/// <summary>Читает сцены генератора с многоугольными 3D-зданиями.</summary>
public sealed class SpatialSceneJsonReader
{
    public SpatialSceneDocument Parse(string json, bool openSky = false, JsonReadLimits? limits = null)
        => ParseDocument(StrictJsonDocument.Parse(json, limits), openSky);

    internal SpatialSceneDocument ParseDocument(JsonElement root, bool openSky)
    {
        JsonInput.Kind(root, JsonValueKind.Object, "$");
        if (root.TryGetProperty("radars", out _) || root.TryGetProperty("solver", out _))
            throw new RadarJsonException("$", "Для расчёта нужна исходная сцена генератора.");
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
            var (roofs, obstacles) = SceneObjectsJson2D.ReadObjects(root, footprint, spatial: true);
            static SpatialBuilding Building(SceneObjectsJson2D.Item item) =>
                new(item.Shape, item.Bottom, item.Bottom + item.Height);
            return new(new SpatialScene(footprint, ground, openSky ? null : ceiling, Building(roofs[0]),
                obstacles.Select(Building), roofs.Skip(1).Select(Building)), roofs[0].Shape.ObjectId!, root);
        }
        catch (ArgumentException error)
        {
            throw new RadarJsonException("$", error.Message, error);
        }
    }
}
