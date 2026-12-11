using System.Text.Json;
using RadarPlacement.Serialization.Internal;

namespace RadarPlacement.Serialization;

/// <summary>Проверяет соглашения формата сцены и разрешённые места установки радаров.</summary>
internal static class SceneContract2D
{
    internal static void ValidateConventions(JsonElement root)
    {
        ValidateCoordinates(root);
        var terrain = JsonInput.Object(root, "terrain", "$");
        JsonInput.Expect(terrain, "type", "flat", "$.terrain");
        JsonInput.Zero(terrain, "elevation", "$.terrain");
        ValidateObservationArea(root);
        ValidateSource(root);
    }

    internal static void ValidateCoordinates(JsonElement root)
    {
        var coordinates = JsonInput.Object(root, "coordinateSystem", "$");
        JsonInput.Expect(coordinates, "type", "localCartesian", "$.coordinateSystem");
        JsonInput.Expect(coordinates, "units", "meters", "$.coordinateSystem");
        JsonInput.Expect(coordinates, "xAxis", "east", "$.coordinateSystem");
        JsonInput.Expect(coordinates, "yAxis", "north", "$.coordinateSystem");
        JsonInput.Expect(coordinates, "zAxis", "up", "$.coordinateSystem");
    }

    internal static void ValidateObservationArea(JsonElement root)
    {
        var observation = JsonInput.Object(root, "observationArea", "$");
        JsonInput.Expect(observation, "type", "terrainSurface", "$.observationArea");
        JsonInput.Expect(observation, "extent", "sceneBounds", "$.observationArea");
        JsonInput.Kind(JsonInput.Required(observation, "excludeObjectFootprints", "$.observationArea"),
            JsonValueKind.True, "$.observationArea.excludeObjectFootprints");
    }

    internal static void ValidateSource(JsonElement root)
    {
        var source = JsonInput.Object(root, "source", "$");
        string sourceType = JsonInput.String(source, "type", "$.source");
        if (sourceType is not ("generated" or "manual" or "openstreetmap"))
            throw new RadarJsonException("$.source.type", "Неизвестный источник сцены.");
    }

    internal static void ValidatePlacement(JsonElement root, string kiiId)
    {
        var zones = JsonInput.Array(root, "radarPlacementZones", "$");
        const string path = "$.radarPlacementZones[0]";
        if (zones.GetArrayLength() != 1)
            throw new RadarJsonException("$.radarPlacementZones", "Для одного КИИ требуется ровно одна зона размещения.");
        var zone = zones[0];
        JsonInput.String(zone, "id", path);
        JsonInput.Expect(zone, "objectId", kiiId, path);
        JsonInput.Expect(zone, "surface", "roof", path);
        var positions = JsonInput.Array(zone, "allowedPositions", path);
        // Ядро всегда рассматривает и периметр, и центр. Нельзя молча проигнорировать
        // более строгий список разрешений и выдать недопустимую установку.
        var values = positions.EnumerateArray().Select(p =>
            JsonInput.Kind(p, JsonValueKind.String, path + ".allowedPositions").GetString()).ToArray();
        if (values.Length != 2 || !values.Contains("outerBoundary") || !values.Contains("center"))
            throw new RadarJsonException(path + ".allowedPositions", "Требуются ровно outerBoundary и center в любом порядке.");
    }
}
