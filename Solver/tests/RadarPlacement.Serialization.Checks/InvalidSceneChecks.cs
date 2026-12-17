using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using RadarPlacement.Serialization;
using static JsonFixtures;

internal static class InvalidSceneChecks
{
    /// <summary>Проверяет поддержку наклонных рёбер и отклонение некорректных контуров.</summary>
    internal static void CheckInvalidGeometry()
    {
        const string path = "$.objects[0].geometry.footprint.outer";
        Require(Read(Changed(r => Outer(r)[0]!["x"] = 4700)).Scene.CriticalInfrastructure.Polygon != null,
            "Наклонное ребро должно сохраниться.");
        BadScene(r => Geometry(r)["footprint"]!["holes"] = JsonNode.Parse("[[{\"x\":4700,\"y\":4700}]]"), "$.objects[0].geometry.footprint.holes");
        BadScene(r => Outer(r).Add(Outer(r)[0]!.DeepClone()), path);
        BadScene(r => Outer(r)[1] = Outer(r)[0]!.DeepClone(), path);
        BadScene(r =>
        {
            var a = Outer(r)[1]!.DeepClone();
            Outer(r)[1] = Outer(r)[2]!.DeepClone();
            Outer(r)[2] = a;
        }, path);
        BadScene(r => Geometry(r)["type"] = "sphere", "$.objects[0].geometry.type");
    }

    /// <summary>Проверяет порядок и идентификаторы объектов, выход за границы и пересечения зданий.</summary>
    internal static void CheckInvalidObjects()
    {
        BadScene(r => Objects(r)[1]!["id"] = "kii-001", "$.objects[1].id");
        BadScene(r => Objects(r)[0]!["type"] = "obstacle", "$.objects[0].type");
        BadScene(r => Objects(r)[1]!["geometry"] = Geometry(r).DeepClone(), "$.objects[1].geometry");
        BadScene(r => r["bounds"]!["max"]!["x"] = 6000, "$.objects[1].geometry");
        BadScene(r => Objects(r)[2]!["geometry"] = Geometry(r, 1).DeepClone(), "$.objects[2].geometry");
    }

    /// <summary>Проверяет отклонение ненулевой высоты в 2D и некорректных числовых значений.</summary>
    internal static void CheckNumbers()
    {
        BadScene(r => Geometry(r)["height"] = 3, "$.objects[0].geometry.height");
        BadScene(r => Geometry(r)["baseElevation"] = 1, "$.objects[0].geometry.baseElevation");
        BadScene(r => r["bounds"]!["max"]!["z"] = 10, "$.bounds.max.z");
        BadScene(r => r["terrain"]!["elevation"] = 1, "$.terrain.elevation");
        var overflow = Fixture().Replace("10000", "1e999", StringComparison.Ordinal);
        Require(Throws<RadarJsonException>(() => Read(overflow)).JsonPath == "$.bounds.max.x", "Переполнение должно проверяться.");
    }

    /// <summary>Проверяет отказ при нарушениях синтаксиса JSON и повторяющихся именах полей.</summary>
    internal static void CheckSyntax()
    {
        Throws<RadarJsonException>(() => Read("{"));
        Throws<RadarJsonException>(() => Read(Fixture() + " {}"));
        Throws<RadarJsonException>(() => Read(Fixture().Replace("\"mode\": \"2D\"", "\"mode\": \"2D\",\"mode\":\"3D\"", StringComparison.Ordinal)));
        Throws<RadarJsonException>(() => Read("/*comment*/" + Fixture()));
        Throws<RadarJsonException>(() => Read(Changed(r => r["extension"] = JsonNode.Parse("{\"valid\":1}"))
            .Replace("\"valid\":1", "\"valid\":1,\"valid\":2", StringComparison.Ordinal)));
    }

    /// <summary>Проверяет ограничения размера и глубины входного документа.</summary>
    internal static void CheckReadLimits()
    {
        var reader = new SceneJsonReader2D();
        Throws<RadarJsonException>(() => reader.Parse(Fixture(), new() { MaxBytes = 100 }));
        Throws<RadarJsonException>(() => reader.Parse(Fixture(), new() { MaxDepth = 2 }));
        Throws<ArgumentOutOfRangeException>(() => reader.Parse(Fixture(), new() { MaxDepth = 0 }));
        Throws<ArgumentOutOfRangeException>(() => reader.Parse(Fixture(), new() { MaxBytes = 0 }));
        var unicode = Changed(r => r["note"] = "Привет");
        reader.Parse(unicode, new() { MaxBytes = Encoding.UTF8.GetByteCount(unicode) });
        Throws<RadarJsonException>(() => reader.Parse(unicode, new() { MaxBytes = Encoding.UTF8.GetByteCount(unicode) - 1 }));
    }
}
