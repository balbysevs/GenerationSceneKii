using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using RadarPlacement.Serialization;
using static JsonFixtures;

internal static class ResultChecks
{
    /// <summary>Проверяет сохранность объектов и дополнительных полей исходной сцены при экспорте.</summary>
    internal static void CheckResultPreservation()
    {
        var source = Read(Changed(r =>
        {
            r["note"] = "Учебная сцена";
            r["extension"] = JsonNode.Parse("{\"nested\":[true,null,123]}");
            Objects(r)[0]!["label"] = "Здание КИИ";
        }));
        string originalBefore = source.OriginalJson.GetRawText();
        using var written = JsonDocument.Parse(new ResultJsonWriter2D().Serialize(source, Solve(source)));
        foreach (var property in source.OriginalJson.EnumerateObject())
            Require(JsonNode.DeepEquals(JsonNode.Parse(property.Value.GetRawText()),
                JsonNode.Parse(written.RootElement.GetProperty(property.Name).GetRawText())), "Изменено исходное поле: " + property.Name);
        Require(source.OriginalJson.GetRawText() == originalBefore, "Исходный документ мутировал.");
    }

    /// <summary>Сверяет координаты, ссылки, параметры и показатели экспортированного результата.</summary>
    internal static void CheckResultContract()
    {
        var source = Read();
        var result = Solve(source);
        string json = new ResultJsonWriter2D().Serialize(source, result);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var radars = root.GetProperty("radars");
        Require(radars.GetArrayLength() == result.Radars.Count, "Неверное количество радаров.");
        for (int i = 0; i < radars.GetArrayLength(); i++)
        {
            var r = radars[i];
            Require(r.GetProperty("objectId").GetString() == source.KiiObjectId, "Потеряна связь с КИИ.");
            Require(r.GetProperty("position").GetProperty("x").GetDouble() == result.Radars[i].Position.X, "Неверная координата.");
            Require(r.GetProperty("position").GetProperty("z").GetDouble() == 0, "2D должна иметь Z=0.");
            Require(r.GetProperty("radius").GetDouble() == 3000, "Неверный радиус.");
        }
        var solver = root.GetProperty("solver");
        Require(solver.GetProperty("globallyOptimalForDiscreteModel").GetBoolean(), "Нет признака оптимальности.");
        Require(!solver.TryGetProperty("coverageGrid", out _), "Большая карта должна быть опциональной.");
        Require(solver.GetProperty("coverage").GetProperty("coveredCellCount").GetInt32() == result.Coverage.CoveredCellCount, "Неверные показатели.");
        Require(new SolverSettingsJson().Parse(solver.GetProperty("settings").GetRawText()) == Settings(), "Настройки нельзя воспроизвести.");
        File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "sample-result-2d.json"), json + Environment.NewLine, new UTF8Encoding(false));
    }

    /// <summary>Проверяет уникальность идентификаторов радаров, в том числе при совпадающих позициях.</summary>
    internal static void CheckRadarIdentifiers()
    {
        var source = Read(Changed(r => Objects(r)[1]!["id"] = "radar-001"));
        var settings = Settings(10) with { Discretization = Settings().Discretization with { CandidateStep = 10000 } };
        var result = Solve(source, settings);
        using var document = JsonDocument.Parse(new ResultJsonWriter2D().Serialize(source, result));
        var ids = document.RootElement.GetProperty("radars").EnumerateArray().Select(r => r.GetProperty("id").GetString()).ToArray();
        Require(ids.Length == 10 && ids.Distinct().Count() == 10 && !ids.Contains("radar-001"), "Идентификаторы должны быть уникальны даже при одинаковых координатах.");
    }

    /// <summary>Проверяет отклонение результата чужой сцены и попытки загрузить результат как исходный документ.</summary>
    internal static void CheckResultAssociation()
    {
        var first = Read();
        var second = Read();
        var writer = new ResultJsonWriter2D();
        Throws<ArgumentException>(() => writer.Serialize(first, Solve(second)));
        Throws<RadarJsonException>(() => Read(writer.Serialize(first, Solve(first))));
        BadScene(r => r["solver"] = new JsonObject(), "$");
        BadScene(r => r["radars"] = new JsonArray(), "$");
    }
}
