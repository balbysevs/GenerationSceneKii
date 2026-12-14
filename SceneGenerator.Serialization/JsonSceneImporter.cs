using System.Text.Json;
using System.Text.Json.Nodes;
using SceneGenerator.Core.Geometry;
using SceneGenerator.Core.Models;
using SceneGenerator.Serialization.Dto;

namespace SceneGenerator.Serialization;

public sealed record ImportedSceneDocument(Scene Scene, SceneSourceDto Source, string Json, bool Unbounded);

public sealed class JsonSceneImporter
{
    /// <summary>Восстанавливает геометрию для просмотра и сохраняет исходный JSON для расчёта и повторного экспорта.</summary>
    public ImportedSceneDocument Parse(string json)
    {
        string content = json.Length > 0 && json[0] == '\uFEFF' ? json[1..] : json;
        if (JsonNode.Parse(content) is not JsonObject root ||
            root["schemaVersion"]?.GetValue<string>() is not ("1.0" or "1.1"))
            throw new FormatException("Ожидается JSON сцены версии 1.0 или 1.1.");

        if (root.ContainsKey("radars") || root.ContainsKey("solver"))
            throw new FormatException("Выберите исходную сцену. Этот файл содержит результат расчёта.");

        bool unbounded = root["mode"]?.GetValue<string>() == "3D" && root["bounds"]?["max"]?["z"] is null;
        if (unbounded)
        {
            if (root["bounds"]?["max"] is not JsonObject max)
                throw new FormatException("Укажите верхние границы по X и Y.");
            // Для просмотра нужны конечные размеры. Решатель получит исходный JSON.
            max["z"] = 0;
        }

        var dto = root.Deserialize<SceneDto>() ?? throw new FormatException("Отсутствуют данные сцены.");
        var mode = dto.Mode switch
        {
            "2D" => SceneMode.TwoD,
            "3D" => SceneMode.ThreeD,
            _ => throw new FormatException("Ожидается режим 2D или 3D.")
        };
        if (dto.CoordinateSystem is not { Type: "localCartesian", Units: "meters", XAxis: "east", YAxis: "north", ZAxis: "up" })
            throw new FormatException("Ожидаются локальные координаты сцены в метрах.");
        if (dto.Bounds is not { Min: { } min, Max: { } upper } || dto.Objects is not { Count: > 0 })
            throw new FormatException("Укажите границы и объекты сцены.");

        var objects = dto.Objects.Select(CreateObject).ToArray();
        var kii = objects.FirstOrDefault(item => item.Type == SceneObjectType.Kii)
            ?? throw new FormatException("Сцена должна содержать объект КИИ.");
        double top = unbounded ? Math.Max(min.Z + 1, objects.Max(item => item.Geometry.BaseElevation + item.Geometry.Height)) : upper.Z;
        var bounds = new Box3D(new Point3D(min.X, min.Y, min.Z),
            new Size3D(upper.X - min.X, upper.Y - min.Y, top - min.Z));
        var scene = new Scene(dto.SceneId, mode, bounds, kii);
        foreach (var item in objects.Where(item => item.Type == SceneObjectType.Kii && !ReferenceEquals(item, kii)))
            scene.AddKii(item);
        foreach (var item in objects.Where(item => item.Type == SceneObjectType.Obstacle))
            scene.AddObstacle(item);
        return new(scene, dto.Source ?? new SceneSourceDto { Type = "manual" }, json, unbounded);
    }

    private static SceneObject CreateObject(SceneObjectDto item)
    {
        if (item?.Geometry is not { Type: "polygonPrism", Footprint: { Outer: { } outer, Holes: { } holes } } geometry)
            throw new FormatException("Для каждого объекта укажите геометрию polygonPrism с контурами.");
        var type = item.Type switch
        {
            "kii" => SceneObjectType.Kii,
            "obstacle" => SceneObjectType.Obstacle,
            _ => throw new FormatException($"Неизвестный тип объекта «{item.Type}».")
        };
        var footprint = new Polygon2D(outer.Select(ToPoint), holes.Select(hole =>
            hole?.Select(ToPoint) ?? throw new FormatException("Внутренний контур пуст.")));
        return new SceneObject(item.Id, type, new PolygonPrism3D(footprint, geometry.BaseElevation, geometry.Height));
    }

    private static Point2D ToPoint(Point2DDto point) => point is not null
        ? new Point2D(point.X, point.Y)
        : throw new FormatException("Не заданы координаты точки контура.");
}
