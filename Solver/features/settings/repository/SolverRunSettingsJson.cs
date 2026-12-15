using System.Text.Json;
using RadarPlacement.Core.Spatial;
using RadarPlacement.Serialization.Internal;

namespace RadarPlacement.Serialization;

public sealed record SolverRunSettings(SolverSettings2D Common, SpatialDiscretization? Spatial = null, bool OpenSky = false)
{
    /// <summary>Подставляет стандартные параметры 3D при их отсутствии и берёт шаги в плане из общих настроек.</summary>
    public SpatialDiscretization SpatialOptions => (Spatial ?? new SpatialDiscretization()) with { Horizontal = Common.Discretization };
}

/// <summary>Совместимые настройки для оконного и пакетного решателей 2D и 3D.</summary>
public sealed class SolverRunSettingsJson
{
    /// <summary>Читает общие параметры совместимого формата 2D и дополнительные параметры 3D.</summary>
    public SolverRunSettings Parse(string json)
    {
        var root = StrictJsonDocument.Parse(json, null);
        JsonInput.Expect(root, "schemaVersion", "1.0", "$");
        string mode = JsonInput.String(root, "mode", "$");
        switch (mode)
        {
            case "2D":
                JsonInput.OnlyProperties(root, "$", "schemaVersion", "mode", "radarCount", "radius", "discretization");
                return new(SolverSettingsJson.ReadCommon(root));
            case "3D":
                JsonInput.OnlyProperties(root, "$", "schemaVersion", "mode", "radarCount", "radius", "discretization",
                    "verticalStep", "towerStep", "towerPrice", "openSky");
                break;
            default:
                throw new RadarJsonException("$.mode", "Ожидается 2D или 3D.");
        }

        var common = SolverSettingsJson.ReadCommon(root);
        bool openSky = ReadOpenSky(root);
        var spatial = new SpatialDiscretization
        {
            Horizontal = common.Discretization,
            VerticalStep = OptionalNumber(root, "verticalStep", openSky ? 400 : 10),
            TowerStep = OptionalNumber(root, "towerStep", 10),
            TowerPrice = ReadTowerPrice(root)
        };
        spatial.Validate();
        return new(common, spatial, openSky);
    }

    /// <summary>Проверяет параметры и сериализует их в JSON того режима, для которого они заданы.</summary>
    public string Serialize(SolverRunSettings settings)
    {
        SolverSettingsJson.Validate(settings.Common);
        if (settings.Spatial is null) return new SolverSettingsJson().Serialize(settings.Common);
        var spatial = settings.SpatialOptions;
        spatial.Validate();
        return JsonOutput.Serialize(writer =>
        {
            writer.WriteStartObject();
            writer.WriteString("schemaVersion", "1.0");
            writer.WriteString("mode", "3D");
            SolverSettingsJson.WriteCommon(writer, settings.Common);
            writer.WriteNumber("verticalStep", spatial.VerticalStep);
            writer.WriteNumber("towerStep", spatial.TowerStep);
            writer.WriteNumber("towerPrice", spatial.TowerPrice);
            writer.WriteBoolean("openSky", settings.OpenSky);
            writer.WriteEndObject();
        }, indented: true);
    }

    public async Task<SolverRunSettings> LoadAsync(string path, CancellationToken token = default) =>
        Parse(await JsonFiles.ReadAsync(path, null, token).ConfigureAwait(false));

    public Task SaveAsync(SolverRunSettings settings, string path, bool overwrite = false, CancellationToken token = default) =>
        JsonFiles.WriteAsync(path, Serialize(settings), overwrite, token);

    private static double OptionalNumber(JsonElement root, string name, double fallback) =>
        root.TryGetProperty(name, out _) ? JsonInput.Number(root, name, "$") : fallback;

    private static bool ReadOpenSky(JsonElement root)
    {
        if (!root.TryGetProperty("openSky", out var value)) return false;
        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => throw new RadarJsonException("$.openSky", "Ожидается true или false.")
        };
    }

    private static decimal ReadTowerPrice(JsonElement root)
    {
        if (!root.TryGetProperty("towerPrice", out var value)) return SpatialRadar.FullTowerPrice;
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetDecimal(out decimal price))
            throw new RadarJsonException("$.towerPrice", "Ожидается числовой тариф за 30 м вышки.");
        return price;
    }
}
