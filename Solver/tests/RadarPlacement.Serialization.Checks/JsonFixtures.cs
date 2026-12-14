using System.Text.Json;
using System.Text.Json.Nodes;
using RadarPlacement.Core;
using RadarPlacement.Core.Results;
using RadarPlacement.Serialization;

internal static class JsonFixtures
{
    /// <summary>Читает сохранённый пример JSON, экспортированного генератором сцен.</summary>
    internal static string Fixture() => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "generated-2d.json"));

    /// <summary>Возвращает изменяемое дерево исходного примера сцены.</summary>
    internal static JsonObject SceneNode() => JsonNode.Parse(Fixture())!.AsObject();

    /// <summary>Возвращает массив объектов проверяемой сцены.</summary>
    internal static JsonArray Objects(JsonObject root) => root["objects"]!.AsArray();

    /// <summary>Возвращает узел геометрии объекта по его индексу.</summary>
    internal static JsonObject Geometry(JsonObject root, int index = 0) => Objects(root)[index]!["geometry"]!.AsObject();

    /// <summary>Возвращает внешний контур объекта для изменения вершин в тесте.</summary>
    internal static JsonArray Outer(JsonObject root, int index = 0) => Geometry(root, index)["footprint"]!["outer"]!.AsArray();

    /// <summary>Возвращает первую зону допустимой установки радаров.</summary>
    internal static JsonObject Zone(JsonObject root) => root["radarPlacementZones"]![0]!.AsObject();

    /// <summary>Применяет тестовое изменение к свежей копии примера и возвращает её JSON.</summary>
    internal static string Changed(Action<JsonObject> change)
    {
        var root = SceneNode();
        change(root);
        return root.ToJsonString();
    }

    /// <summary>Разбирает переданный JSON или исходный пример сцены.</summary>
    internal static SceneDocument2D Read(string? json = null) => new SceneJsonReader2D().Parse(json ?? Fixture());

    /// <summary>Создаёт настройки с указанным числом радаров и известными шагами сетки.</summary>
    internal static SolverSettings2D Settings(int radarCount = 2) => new()
    {
        Radars = new() { RadarCount = radarCount, Radius = 3000 },
        Discretization = new() { CandidateStep = 500, CoverageStep = 1000 }
    };

    /// <summary>Рассчитывает результат для переданного документа и параметров теста.</summary>
    internal static RadarPlacementResult2D Solve(SceneDocument2D source, SolverSettings2D? settings = null)
    {
        settings ??= Settings();
        return new RadarPlacementSolver2D().Solve(source.Scene, settings.Radars, settings.Discretization);
    }

    /// <summary>Завершает проверку с сообщением при ложном условии.</summary>
    internal static void Require(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }

    /// <summary>Возвращает ожидаемое исключение для проверки его содержимого.</summary>
    internal static T Throws<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T exception) { return exception; }
        throw new InvalidOperationException($"Ожидалось {typeof(T).Name}.");
    }

    /// <summary>Изменяет пример сцены и проверяет путь к ошибочному полю в исключении.</summary>
    internal static void BadScene(Action<JsonObject> change, string path) =>
        Require(Throws<RadarJsonException>(() => Read(Changed(change))).JsonPath == path, "Неверный путь ошибки: " + path);

    /// <summary>Возвращает минимальный корректный JSON настроек для проверок разбора.</summary>
    internal static string SettingsJson() => @"{""schemaVersion"":""1.0"",""mode"":""2D"",""radarCount"":2,""radius"":3000}";

    /// <summary>Подменяет одно поле настроек и сверяет путь ошибки с ожидаемым.</summary>
    internal static void BadSettings(string name, JsonNode? value, string? expectedPath = null)
    {
        var root = JsonNode.Parse(SettingsJson())!.AsObject();
        root[name] = value;
        var error = Throws<RadarJsonException>(() => new SolverSettingsJson().Parse(root.ToJsonString()));
        Require(error.JsonPath == (expectedPath ?? "$." + name), "Неверный путь ошибки настроек.");
    }
}
