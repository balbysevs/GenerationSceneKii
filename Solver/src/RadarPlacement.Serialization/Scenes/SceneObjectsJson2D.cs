using System.Text.Json;
using RadarPlacement.Core.Geometry;
using RadarPlacement.Serialization.Internal;

namespace RadarPlacement.Serialization;

/// <summary>Читает КИИ и помехи в порядке файла, проверяя идентификаторы и взаимное расположение.</summary>
internal static class SceneObjectsJson2D
{
    /// <summary>Читает первый объект как КИИ, затем собирает помехи и проверяет пересечения их оснований.</summary>
    internal static (Rectangle2D Kii, string KiiId, List<Rectangle2D> Obstacles) ReadObjects(JsonElement root, Rectangle2D bounds)
    {
        var objects = JsonInput.Array(root, "objects", "$");
        if (objects.GetArrayLength() == 0) throw new RadarJsonException("$.objects", "Сцена должна содержать КИИ.");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var obstacles = new List<Rectangle2D>();
        var (kiiId, kii) = ReadObject(objects[0], 0, bounds, ids);
        for (int index = 1; index < objects.GetArrayLength(); index++)
        {
            var (_, rectangle) = ReadObject(objects[index], index, bounds, ids);
            if (rectangle.OverlapsInterior(kii) || obstacles.Any(rectangle.OverlapsInterior))
                throw new RadarJsonException($"$.objects[{index}].geometry", "Внутренность объекта пересекается с ранее записанным объектом.");
            obstacles.Add(rectangle);
        }
        return (kii, kiiId, obstacles);
    }

    /// <summary>Проверяет идентификатор, ожидаемый тип, геометрию объекта и его положение в границах сцены.</summary>
    private static (string Id, Rectangle2D Rectangle) ReadObject(JsonElement item, int index,
        Rectangle2D bounds, HashSet<string> ids)
    {
        string path = $"$.objects[{index}]";
        string id = JsonInput.String(item, "id", path);
        if (!ids.Add(id)) throw new RadarJsonException(path + ".id", "Идентификаторы объектов должны быть уникальны.");
        string type = JsonInput.String(item, "type", path);
        if (type != (index == 0 ? "kii" : "obstacle"))
            throw new RadarJsonException(path + ".type", "Первым должен быть единственный КИИ, далее — только obstacle.");
        var rectangle = SceneGeometryJson2D.ReadGeometry(JsonInput.Object(item, "geometry", path), path + ".geometry");
        if (!bounds.Contains(rectangle)) throw new RadarJsonException(path + ".geometry", "Объект выходит за границы сцены.");
        return (id, rectangle);
    }
}
