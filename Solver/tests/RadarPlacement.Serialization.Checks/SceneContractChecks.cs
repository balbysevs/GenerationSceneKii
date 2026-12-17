using System.Text.Json;
using System.Text.Json.Nodes;
using RadarPlacement.Serialization;
using static JsonFixtures;

internal static class SceneContractChecks
{
    /// <summary>Проверяет чтение настоящего примера экспорта генератора.</summary>
    internal static void CheckGeneratorFixture()
    {
        var source = Read();
        Require(source.SceneId == "generator-compatibility-2d" && source.KiiObjectId == "kii-001", "Потеряны идентификаторы.");
        Require(source.Scene.Bounds.Width == 10000 && source.Scene.CriticalInfrastructure.Width == 1000, "Неверные размеры.");
        Require(source.Scene.Obstacles.Count == 2 && source.Scene.Obstacles[1].Height == 80, "Неверные помехи.");
        // OriginalJson остаётся доступен после освобождения внутреннего JsonDocument.
        Require(source.OriginalJson.GetProperty("source").GetProperty("seed").GetInt32() == 123, "Потеряны метаданные.");
    }

    /// <summary>Проверяет чтение сцены без помех и допустимые направления обхода прямоугольника.</summary>
    internal static void CheckRectangleOrder()
    {
        var root = SceneNode();
        var points = Outer(root).Select(p => p!.DeepClone()).Reverse().ToArray();
        Geometry(root)["footprint"]!["outer"] = new JsonArray(points.Skip(1).Concat(points.Take(1)).ToArray());
        while (Objects(root).Count > 1) Objects(root).RemoveAt(1);
        Require(Read(root.ToJsonString()).Scene.Obstacles.Count == 0, "Допустимая сцена без помех отклонена.");
    }

    internal static void CheckMultipleRoofs()
    {
        var root = SceneNode();
        root["schemaVersion"] = "1.1";
        Objects(root)[1]!["type"] = "kii";
        var zone = Zone(root).DeepClone();
        zone["id"] = "new-roof";
        zone["objectId"] = Objects(root)[1]!["id"]!.DeepClone();
        root["radarPlacementZones"]!.AsArray().Insert(0, zone);
        var source = Read(root.ToJsonString());
        var result = Solve(source, Settings(10) with { Discretization = new() { CandidateStep = 2000, CoverageStep = 1000 } });
        using var output = JsonDocument.Parse(new ResultJsonWriter2D().Serialize(source, result));
        var ids = output.RootElement.GetProperty("radars").EnumerateArray().Select(r => r.GetProperty("objectId").GetString()).ToHashSet();
        Require(ids.SetEquals(source.Scene.Roofs.Select(r => r.ObjectId)), "Потеряны ссылки на здания.");
        zone["objectId"] = source.KiiObjectId;
        Throws<RadarJsonException>(() => Read(root.ToJsonString()));
    }

    /// <summary>Проверяет отклонение неподдерживаемой версии, режима 3D и лишнего КИИ.</summary>
    internal static void CheckUnsupportedScenes()
    {
        BadScene(r => r["mode"] = "3D", "$.mode");
        BadScene(r => r["schemaVersion"] = "1.1", "$.schemaVersion");
        BadScene(r => Objects(r)[1]!["type"] = "kii", "$.objects[1].type");
    }

    /// <summary>Проверяет диагностику обязательных полей и типов значений.</summary>
    internal static void CheckRequiredFields()
    {
        foreach (string name in new[] { "sceneId", "mode", "schemaVersion", "bounds", "objects", "coordinateSystem", "source", "terrain", "observationArea", "radarPlacementZones" })
            BadScene(r => r.Remove(name), "$." + name);
        BadScene(r => Geometry(r).Remove("height"), "$.objects[0].geometry.height");
        BadScene(r => r["objects"] = null, "$.objects");
        BadScene(r => r["objects"] = new JsonArray(), "$.objects");
        BadScene(r => r["sceneId"] = " ", "$.sceneId");
        BadScene(r => r["bounds"]!["min"]!["x"] = "0", "$.bounds.min.x");
        Throws<RadarJsonException>(() => Read("[]"));
        Throws<RadarJsonException>(() => Read("null"));
    }

    /// <summary>Проверяет требования формата к осям, поверхности и наблюдаемой области.</summary>
    internal static void CheckConventions()
    {
        BadScene(r => r["coordinateSystem"]!["units"] = "kilometers", "$.coordinateSystem.units");
        BadScene(r => r["coordinateSystem"]!["yAxis"] = "south", "$.coordinateSystem.yAxis");
        BadScene(r => r["terrain"]!["type"] = "heightMap", "$.terrain.type");
        BadScene(r => r["observationArea"]!["excludeObjectFootprints"] = false, "$.observationArea.excludeObjectFootprints");
        BadScene(r => r["observationArea"]!["type"] = "airVolume", "$.observationArea.type");
        BadScene(r => r["source"]!["type"] = "unknown", "$.source.type");
    }

    /// <summary>Проверяет ссылку на объект, тип поверхности и разрешённые позиции установки.</summary>
    internal static void CheckPlacementRules()
    {
        BadScene(r => Zone(r)["objectId"] = "missing", "$.radarPlacementZones[0].objectId");
        BadScene(r => Zone(r)["surface"] = "ground", "$.radarPlacementZones[0].surface");
        BadScene(r => Zone(r)["allowedPositions"] = new JsonArray("center"), "$.radarPlacementZones[0].allowedPositions");
        BadScene(r => Zone(r)["allowedPositions"] = new JsonArray("outerBoundary", "center", "interior"), "$.radarPlacementZones[0].allowedPositions");
        BadScene(r => r["radarPlacementZones"] = new JsonArray(), "$.radarPlacementZones");
        Read(Changed(r => Zone(r)["allowedPositions"] = new JsonArray("center", "outerBoundary")));
    }
}
