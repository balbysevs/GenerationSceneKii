using System.Text.Json;
using RadarPlacement.Core.Results;

namespace RadarPlacement.Serialization;

/// <summary>Экспорт абсолютных координат и высот вышек над крышей КИИ.</summary>
internal static class RadarArrayJson3D
{
    /// <summary>Записывает радары, радиусы, высоты и индивидуальную стоимость.</summary>
    internal static void Write(Utf8JsonWriter writer, string kiiId, string[] ids, RadarPlacementResult3D result)
    {
        writer.WriteStartArray("radars");
        for (int i = 0; i < result.Radars.Count; i++)
        {
            var radar = result.Radars[i];
            writer.WriteStartObject();
            writer.WriteString("id", ids[i]);
            writer.WriteString("objectId", result.Scene.Roofs[radar.RoofIndex].Footprint.ObjectId ?? kiiId);
            writer.WriteStartObject("position");
            writer.WriteNumber("x", radar.Position.X);
            writer.WriteNumber("y", radar.Position.Y);
            writer.WriteNumber("z", radar.Position.Z);
            writer.WriteEndObject();
            writer.WriteNumber("radius", radar.Radius);
            writer.WriteNumber("towerHeight", radar.TowerHeight);
            writer.WriteNumber("towerCost", radar.TowerCost);
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
    }
}
