using System.Text.Json;
using RadarPlacement.Core.Results;

namespace RadarPlacement.Serialization;

/// <summary>Присваивает радарам свободные идентификаторы и записывает их координаты.</summary>
internal static class RadarArrayJson
{
    internal static string[] CreateIds(JsonElement original, int count)
    {
        var used = original.GetProperty("objects").EnumerateArray()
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

    internal static void Write(Utf8JsonWriter writer, string kiiId, string[] ids, RadarPlacementResult2D result)
    {
        writer.WriteStartArray("radars");
        for (int i = 0; i < result.Radars.Count; i++)
        {
            var radar = result.Radars[i];
            writer.WriteStartObject();
            writer.WriteString("id", ids[i]);
            writer.WriteString("objectId", radar.ObjectId ?? kiiId);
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
