using System.Text.Json;
using RadarPlacement.Core.Configuration;
using RadarPlacement.Serialization.Internal;

namespace RadarPlacement.Serialization;

/// <summary>Чтение и запись шагов по Z и стоимости вышек.</summary>
internal static class SpatialSettingsJson
{
    /// <summary>Читает необязательный раздел spatial, строго проверяя имена полей.</summary>
    internal static SpatialSettings Read(JsonElement root, bool openSky)
    {
        var defaults = new SpatialSettings();
        bool legacy = root.TryGetProperty("verticalStep", out _) || root.TryGetProperty("towerStep", out _) ||
            root.TryGetProperty("towerPrice", out _);
        if (!root.TryGetProperty("spatial", out var spatial))
        {
            if (!legacy && !root.TryGetProperty("openSky", out _)) return defaults;
            return new()
            {
                VerticalCoverageStep = ReadNumber(root, "verticalStep", openSky ? 400 : 10, "$"),
                TowerHeightStep = ReadNumber(root, "towerStep", defaults.TowerHeightStep, "$"),
                TowerCostAt30Meters = ReadPrice(root, "towerPrice", defaults.TowerCostAt30Meters, "$")
            };
        }
        if (legacy) throw new RadarJsonException("$.spatial", "Используйте один формат параметров 3D.");
        const string path = "$.spatial";
        JsonInput.OnlyProperties(spatial, path, "verticalCoverageStep", "towerHeightStep", "towerCostAt30Meters");
        return new()
        {
            VerticalCoverageStep = ReadNumber(spatial, "verticalCoverageStep", defaults.VerticalCoverageStep, path),
            TowerHeightStep = ReadNumber(spatial, "towerHeightStep", defaults.TowerHeightStep, path),
            TowerCostAt30Meters = ReadPrice(spatial, "towerCostAt30Meters", defaults.TowerCostAt30Meters, path)
        };
    }

    internal static bool ReadOpenSky(JsonElement root)
    {
        if (!root.TryGetProperty("openSky", out JsonElement value))
            return false;

        switch (value.ValueKind)
        {
            case JsonValueKind.True:
                return true;
            case JsonValueKind.False:
                return false;
            default:
                throw new RadarJsonException("$.openSky", "Ожидается true или false.");
        }
    }

    private static double ReadNumber(JsonElement value, string name, double fallback, string path) =>
        value.TryGetProperty(name, out _) ? JsonInput.Number(value, name, path) : fallback;

    private static decimal ReadPrice(JsonElement value, string name, decimal fallback, string path)
    {
        if (!value.TryGetProperty(name, out var price)) return fallback;
        if (price.ValueKind != JsonValueKind.Number || !price.TryGetDecimal(out decimal cost))
            throw new RadarJsonException(path + "." + name, "Требуется цена в диапазоне Decimal.");
        return cost;
    }

    /// <summary>Записывает все дополнительные параметры 3D.</summary>
    internal static void Write(Utf8JsonWriter writer, SpatialSettings settings)
    {
        writer.WriteStartObject("spatial");
        writer.WriteNumber("verticalCoverageStep", settings.VerticalCoverageStep);
        writer.WriteNumber("towerHeightStep", settings.TowerHeightStep);
        writer.WriteNumber("towerCostAt30Meters", settings.TowerCostAt30Meters);
        writer.WriteEndObject();
    }
}
