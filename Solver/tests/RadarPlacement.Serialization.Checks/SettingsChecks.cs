using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using RadarPlacement.Serialization;
using static JsonFixtures;

internal static class SettingsChecks
{
    /// <summary>Проверяет обязательные параметры и подстановку настроек дискретизации по умолчанию.</summary>
    internal static void CheckDefaultSettings()
    {
        var parsed = new SolverSettingsJson().Parse(SettingsJson());
        Require(parsed.Radars.RadarCount == 2 && parsed.Discretization.CandidateStep == 100, "Неверные значения по умолчанию.");
        Require(parsed.Discretization.MaxBitsetBytes == 256L * 1024 * 1024, "Потерян лимит памяти.");
        foreach (string name in new[] { "schemaVersion", "mode", "radarCount", "radius" })
        {
            var root = JsonNode.Parse(SettingsJson())!.AsObject();
            root.Remove(name);
            Require(Throws<RadarJsonException>(() => new SolverSettingsJson().Parse(root.ToJsonString())).JsonPath == "$." + name,
                "Не проверено обязательное поле настроек.");
        }
    }

    /// <summary>Проверяет граничные значения параметров и пути ошибок диапазона.</summary>
    internal static void CheckSettingsRanges()
    {
        foreach (int count in new[] { 0, -1, 11 }) BadSettings("radarCount", JsonValue.Create(count));
        BadSettings("radarCount", JsonValue.Create(2.5));
        foreach (double radius in new[] { 0, 2999.99, 7000.01 }) BadSettings("radius", JsonValue.Create(radius));
        foreach (int radius in new[] { 3000, 7000 })
            foreach (int count in new[] { 1, 10 })
                SolverSettingsJson.Validate(new() { Radars = new() { RadarCount = count, Radius = radius } });
        Throws<RadarJsonException>(() => new SolverSettingsJson().Serialize(new() { Radars = new() { Radius = double.NaN } }));
    }

    /// <summary>Проверяет отклонение неизвестных полей, значений null и недопустимых лимитов.</summary>
    internal static void CheckSettingsStructure()
    {
        BadSettings("radarcount", JsonValue.Create(2));
        BadSettings("radius", JsonValue.Create("3000"));
        BadSettings("discretization", null);
        foreach (string name in new[] { "candidateStep", "coverageStep", "maxCandidatePositions", "maxGridCells", "maxBitsetBytes" })
            BadSettings("discretization", new JsonObject { [name] = 0 }, "$.discretization." + name);
        BadSettings("discretization", new JsonObject { ["coverageStepp"] = 500 }, "$.discretization.coverageStepp");
        BadSettings("discretization", new JsonObject { ["maxGridCells"] = (long)int.MaxValue + 1 }, "$.discretization.maxGridCells");
    }

    /// <summary>Проверяет запись и обратное чтение настроек при русской культуре процесса.</summary>
    internal static void CheckSettingsRoundTrip()
    {
        var codec = new SolverSettingsJson();
        var settings = Settings() with { Discretization = Settings().Discretization with { CandidateStep = 12.5, MaxBitsetBytes = 5_000_000_000 } };
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
            string json = codec.Serialize(settings);
            Require(json.Contains("12.5", StringComparison.Ordinal), "Дробь должна иметь точку независимо от культуры.");
            Require(codec.Parse(json) == settings && codec.Parse(codec.Serialize(settings, false)) == settings, "Настройки изменились при round-trip.");
        }
        finally { CultureInfo.CurrentCulture = previous; }
    }
}
