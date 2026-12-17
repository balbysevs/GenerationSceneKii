using System.Text.Json;
using RadarPlacement.Serialization.Internal;

namespace RadarPlacement.Serialization;

/// <summary>Проверяет соглашения формата сцены и разрешённые места установки радаров.</summary>
internal static class SceneContract2D
{
    /// <summary>Проверяет систему координат, плоскую поверхность, область наблюдения и тип источника.</summary>
    internal static void ValidateConventions(JsonElement root, double groundElevation = 0, bool spatial = false)
    {
        var coordinates = JsonInput.Object(root, "coordinateSystem", "$");
        JsonInput.Expect(coordinates, "type", "localCartesian", "$.coordinateSystem");
        JsonInput.Expect(coordinates, "units", "meters", "$.coordinateSystem");
        JsonInput.Expect(coordinates, "xAxis", "east", "$.coordinateSystem");
        JsonInput.Expect(coordinates, "yAxis", "north", "$.coordinateSystem");
        JsonInput.Expect(coordinates, "zAxis", "up", "$.coordinateSystem");
        var terrain = JsonInput.Object(root, "terrain", "$");
        JsonInput.Expect(terrain, "type", "flat", "$.terrain");
        if (!spatial) JsonInput.Zero(terrain, "elevation", "$.terrain");
        else if (JsonInput.Number(terrain, "elevation", "$.terrain") != groundElevation)
            throw new RadarJsonException("$.terrain.elevation", "Отметка земли должна совпадать с bounds.min.z.");
        var observation = JsonInput.Object(root, "observationArea", "$");
        string observationType = JsonInput.String(observation, "type", "$.observationArea");
        if (observationType != "terrainSurface" && !(spatial && observationType == "airVolume"))
            throw new RadarJsonException("$.observationArea.type", "Неподдерживаемая область наблюдения.");
        JsonInput.Expect(observation, "extent", "sceneBounds", "$.observationArea");
        string exclusion = observationType == "airVolume" ? "excludeObjectVolumes" : "excludeObjectFootprints";
        JsonInput.Kind(JsonInput.Required(observation, exclusion, "$.observationArea"),
            JsonValueKind.True, "$.observationArea." + exclusion);
        var source = JsonInput.Object(root, "source", "$");
        string sourceType = JsonInput.String(source, "type", "$.source");
        if (sourceType is not ("generated" or "manual" or "openstreetmap"))
            throw new RadarJsonException("$.source.type", "Неизвестный источник сцены.");
    }

    /// <summary>Проверяет, что зона установки относится к крыше КИИ и разрешает её внешний край и центр.</summary>
    internal static void ValidatePlacement(JsonElement root, IEnumerable<string> ids)
    {
        var zones = JsonInput.Array(root, "radarPlacementZones", "$");
        var zoneIds = new HashSet<string>(StringComparer.Ordinal);
        var remaining = ids.ToHashSet(StringComparer.Ordinal);
        if (zones.GetArrayLength() != remaining.Count)
            throw new RadarJsonException("$.radarPlacementZones", "Для каждого КИИ требуется одна зона размещения.");
        for (int i = 0; i < zones.GetArrayLength(); i++)
        {
            var zone = zones[i];
            string path = $"$.radarPlacementZones[{i}]";
            if (!zoneIds.Add(JsonInput.String(zone, "id", path)))
                throw new RadarJsonException(path + ".id", "Повторный идентификатор зоны.");
            if (!remaining.Remove(JsonInput.String(zone, "objectId", path)))
                throw new RadarJsonException(path + ".objectId", "Неизвестный или повторный КИИ.");
            ValidateZone(zone, path);
        }
    }

    private static void ValidateZone(JsonElement zone, string path)
    {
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
