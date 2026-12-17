using System.Text.Json;
using RadarPlacement.Core.Results;

namespace RadarPlacement.Serialization;

/// <summary>Присваивает радарам свободные идентификаторы и записывает их координаты.</summary>
internal static class RadarArrayJson
{
    /// <summary>Подбирает идентификаторы радаров, свободные среди объектов исходной сцены и ранее названных радаров.</summary>
    internal static string[] CreateIds(SceneDocument2D source, int count)
        => CreateIds(source.OriginalJson, count);

    /// <summary>Подбирает свободные идентификаторы по исходному JSON любого режима.</summary>
    internal static string[] CreateIds(JsonElement source, int count)
    {
        var used = source.GetProperty("objects").EnumerateArray()
            .Select(item => item.GetProperty("id").GetString()!).ToHashSet(StringComparer.Ordinal);
        var ids = new string[count];
        int sequence = 1;
        for (int i = 0; i < count; i++)
        {
            string id;
            do { id = $"radar-{sequence++:D3}"; } while (!used.Add(id));
            ids[i] = id;
        }
        return ids;
    }

    /// <summary>Записывает для каждой установки идентификатор, ссылку на КИИ, координаты и радиус.</summary>
    internal static void Write(Utf8JsonWriter writer, string kiiId, string[] ids, RadarPlacementResult2D result)
    {
        writer.WriteStartArray("radars");
        for (int i = 0; i < result.Radars.Count; i++)
        {
            var radar = result.Radars[i];
            writer.WriteStartObject();
            writer.WriteString("id", ids[i]);
            writer.WriteString("objectId", result.Scene.Roofs[radar.RoofIndex].ObjectId ?? kiiId);
            writer.WriteStartObject("position");
            writer.WriteNumber("x", radar.Position.X);
            writer.WriteNumber("y", radar.Position.Y);
            writer.WriteNumber("z", 0);
            writer.WriteEndObject();
            writer.WriteNumber("radius", radar.Radius);
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
    }
}
