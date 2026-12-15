using System.Text.Json;
using System.Text.Json.Nodes;
using RadarPlacement.Core;
using RadarPlacement.Core.Results;
using RadarPlacement.Serialization;

internal static class JsonFixtures
{
    internal static string Fixture() => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "generated-2d.json"));
    internal static JsonObject SceneNode() => JsonNode.Parse(Fixture())!.AsObject();
    internal static JsonArray Objects(JsonObject root) => root["objects"]!.AsArray();
    internal static JsonObject Geometry(JsonObject root, int index = 0) => Objects(root)[index]!["geometry"]!.AsObject();
    internal static JsonArray Outer(JsonObject root, int index = 0) => Geometry(root, index)["footprint"]!["outer"]!.AsArray();
    internal static JsonObject Zone(JsonObject root) => root["radarPlacementZones"]![0]!.AsObject();
    internal static string Changed(Action<JsonObject> change)
    {
        var root = SceneNode();
        change(root);
        return root.ToJsonString();
    }
    internal static SceneDocument2D Read(string? json = null) => new SceneJsonReader2D().Parse(json ?? Fixture());
    internal static SolverSettings2D Settings(int radarCount = 2) => new()
    {
        Radars = new() { RadarCount = radarCount, Radius = 3000 },
        Discretization = new() { CandidateStep = 500, CoverageStep = 1000 }
    };
    internal static RadarPlacementResult2D Solve(SceneDocument2D source, SolverSettings2D? settings = null)
    {
        settings ??= Settings();
        return new RadarPlacementSolver2D().Solve(source.Scene, settings.Radars, settings.Discretization);
    }
    internal static void Require(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }
    internal static T Throws<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T exception) { return exception; }
        throw new InvalidOperationException($"Ожидалось {typeof(T).Name}.");
    }
    internal static void BadScene(Action<JsonObject> change, string path) =>
        Require(Throws<RadarJsonException>(() => Read(Changed(change))).JsonPath == path, "Неверный путь ошибки: " + path);
    internal static string SettingsJson() => """{"schemaVersion":"1.0","mode":"2D","radarCount":2,"radius":3000}""";
    internal static void BadSettings(string name, JsonNode? value, string? expectedPath = null)
    {
        var root = JsonNode.Parse(SettingsJson())!.AsObject();
        root[name] = value;
        var error = Throws<RadarJsonException>(() => new SolverSettingsJson().Parse(root.ToJsonString()));
        Require(error.JsonPath == (expectedPath ?? "$." + name), "Неверный путь ошибки настроек.");
    }
}
