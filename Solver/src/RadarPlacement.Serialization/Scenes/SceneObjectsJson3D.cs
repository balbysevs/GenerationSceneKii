using System.Text.Json;
using RadarPlacement.Core.Geometry;
using RadarPlacement.Serialization.Internal;

namespace RadarPlacement.Serialization;

/// <summary>Читает идентификаторы и прямоугольные объёмы зданий.</summary>
internal static class SceneObjectsJson3D
{
    /// <summary>Проверяет порядок объектов и уникальность идентификаторов, возвращает КИИ первым.</summary>
    internal static (string KiiId, Building3D[] Buildings) Read(JsonElement root)
    {
        var objects = JsonInput.Array(root, "objects", "$");
        if (objects.GetArrayLength() == 0) throw new RadarJsonException("$.objects", "Отсутствует КИИ.");
        var buildings = new Building3D[objects.GetArrayLength()];
        var ids = new HashSet<string>(StringComparer.Ordinal);
        string kiiId = "";
        for (int index = 0; index < buildings.Length; index++)
        {
            string path = $"$.objects[{index}]";
            var item = objects[index];
            string id = JsonInput.String(item, "id", path);
            if (!ids.Add(id)) throw new RadarJsonException(path + ".id", "Повторный идентификатор.");
            JsonInput.Expect(item, "type", index == 0 ? "kii" : "obstacle", path);
            if (index == 0) kiiId = id;
            string geometryPath = path + ".geometry";
            var geometry = JsonInput.Object(item, "geometry", path);
            JsonInput.Expect(geometry, "type", "polygonPrism", geometryPath);
            var footprint = SceneGeometryJson2D.ReadFootprint(geometry, geometryPath);
            double elevation = JsonInput.Number(geometry, "baseElevation", geometryPath);
            double height = JsonInput.Number(geometry, "height", geometryPath);
            try { buildings[index] = new(footprint, elevation, height); }
            catch (ArgumentException error) { throw new RadarJsonException(geometryPath, error.Message, error); }
        }
        return (kiiId, buildings);
    }
}
