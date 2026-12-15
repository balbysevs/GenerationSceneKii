using System.Text.Json;
using RadarPlacement.Core.Geometry;
using RadarPlacement.Serialization.Internal;

namespace RadarPlacement.Serialization;

/// <summary>Общие правила для плоских и пространственных сцен генератора.</summary>
internal static class SceneObjectsJson2D
{
    internal sealed record Item(Footprint2D Shape, double Bottom, double Height);

    internal static (Item[] Roofs, Item[] Obstacles) ReadObjects(JsonElement root, Rectangle2D bounds, bool spatial)
    {
        string version = JsonInput.String(root, "schemaVersion", "$");
        if (version is not ("1.0" or "1.1"))
            throw new RadarJsonException("$.schemaVersion", "Ожидается версия 1.0 или 1.1.");
        var objects = JsonInput.Array(root, "objects", "$");
        if (objects.GetArrayLength() == 0) throw new RadarJsonException("$.objects", "Сцена должна содержать КИИ.");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var items = new List<Item>();
        int roofs = 0;
        foreach (var item in objects.EnumerateArray())
        {
            int index = items.Count;
            string path = $"$.objects[{index}]";
            string id = JsonInput.String(item, "id", path);
            if (!ids.Add(id)) throw new RadarJsonException(path + ".id", "Идентификаторы объектов должны быть уникальны.");
            string type = JsonInput.String(item, "type", path);
            if (type == "kii" && index == roofs && (index == 0 || version == "1.1")) roofs++;
            else if (index == 0 || type != "obstacle")
                throw new RadarJsonException(path + ".type", "Сначала укажите КИИ, затем помехи. Для нескольких КИИ нужна версия 1.1.");

            var geometry = JsonInput.Object(item, "geometry", path);
            path += ".geometry";
            JsonInput.Expect(geometry, "type", "polygonPrism", path);
            if (!spatial)
            {
                JsonInput.Zero(geometry, "baseElevation", path);
                JsonInput.Zero(geometry, "height", path);
            }
            var shape = SceneGeometryJson2D.ReadFootprint(geometry, path) with { ObjectId = id };
            if (!bounds.Contains(shape)) throw new RadarJsonException(path, "Объект выходит за границы сцены.");
            if (items.Any(previous => shape.OverlapsInterior(previous.Shape)))
                throw new RadarJsonException(path, "Объект пересекается с ранее записанным объектом.");
            items.Add(new(shape, JsonInput.Number(geometry, "baseElevation", path), JsonInput.Number(geometry, "height", path)));
        }
        if (version == "1.1" && roofs < 2)
            throw new RadarJsonException("$.schemaVersion", "Для одного КИИ генератор использует версию 1.0.");
        SceneContract2D.ValidatePlacement(root, items.Take(roofs).Select(i => i.Shape.ObjectId!));
        return (items.Take(roofs).ToArray(), items.Skip(roofs).ToArray());
    }
}
