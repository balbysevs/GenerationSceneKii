using System.Text.Json.Nodes;
using RadarPlacement.Serialization;
using static JsonFixtures;

internal static class SpatialInputChecks
{
    /// <summary>Проверяет формат генератора, объёмную область и необязательную верхнюю границу.</summary>
    internal static void Scenes()
    {
        var reader = new SceneJsonReader3D();
        var node = SpatialJsonFixtures.Node();
        var doc = reader.Parse(node.ToJsonString());
        Require(doc.Scene.UpperElevation == 50 && doc.Scene.CriticalInfrastructure.Height == 20, "Высоты потеряны.");
        node["bounds"]!["max"]!.AsObject().Remove("z");
        Require(reader.Parse(node.ToJsonString()).Scene.UpperElevation is null, "Пропуск верхней границы потерян.");
        node["bounds"]!["max"]!["z"] = null;
        Require(reader.Parse(node.ToJsonString()).Scene.UpperElevation is null, "Null верхней границы потерян.");
        node["observationArea"] = new JsonObject
        { ["type"] = "airVolume", ["extent"] = "sceneBounds", ["excludeObjectVolumes"] = true };
        reader.Parse(node.ToJsonString());
        node["objects"]![0]!["geometry"]!["height"] = -1;
        Throws<RadarJsonException>(() => reader.Parse(node.ToJsonString()));
        node = SpatialJsonFixtures.Node();
        node["objects"]![1]!["id"] = node["objects"]![0]!["id"]!.GetValue<string>();
        Throws<RadarJsonException>(() => reader.Parse(node.ToJsonString()));
        node = SpatialJsonFixtures.Node();
        node["bounds"]!["max"]!["z"] = 10;
        Throws<RadarJsonException>(() => reader.Parse(node.ToJsonString()));
        node = SpatialJsonFixtures.Node();
        node["objects"]![0]!["geometry"]!["footprint"]!["outer"]![1]!["y"] = 4567;
        Require(reader.Parse(node.ToJsonString()).Scene.Roofs[0].Footprint.Polygon != null, "Потерян наклон крыши.");
    }

    /// <summary>Проверяет запись, чтение, точную цену Decimal и диагностику параметров 3D.</summary>
    internal static void Settings()
    {
        var codec = new SolverSettingsJson();
        var settings = SpatialJsonFixtures.Settings();
        settings = settings with { Spatial = settings.Spatial! with { TowerCostAt30Meters = 400000.01m } };
        Require(codec.Parse(codec.Serialize(settings)) == settings, "Параметры 3D изменились при записи.");
        var node = JsonNode.Parse(codec.Serialize(settings))!.AsObject();
        node.Remove("spatial");
        Require(codec.Parse(node.ToJsonString()).Spatial is not null, "Потеряны значения по умолчанию 3D.");
        foreach (string name in new[] { "verticalCoverageStep", "towerHeightStep", "towerCostAt30Meters", "unknown" })
        {
            var bad = JsonNode.Parse(codec.Serialize(settings))!.AsObject();
            bad["spatial"]![name] = -1;
            Require(Throws<RadarJsonException>(() => codec.Parse(bad.ToJsonString())).JsonPath == "$.spatial." + name, "Путь ошибки неверен.");
        }
        node["spatial"] = new JsonObject { ["towerCostAt30Meters"] = "400000" };
        Throws<RadarJsonException>(() => codec.Parse(node.ToJsonString()));
    }
}
