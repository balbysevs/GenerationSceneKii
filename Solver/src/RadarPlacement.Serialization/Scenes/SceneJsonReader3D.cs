using System.Text.Json;
using RadarPlacement.Core.Geometry;
using RadarPlacement.Core.Models;
using RadarPlacement.Serialization.Internal;

namespace RadarPlacement.Serialization;

/// <summary>Читает сцены 3D версий 1.0 и 1.1.</summary>
public sealed class SceneJsonReader3D
{
    /// <summary>Читает строку JSON. Пропущенный или null bounds.max.z означает неограниченную высоту.</summary>
    public SceneDocument3D Parse(string json, JsonReadLimits? limits = null) =>
        ParseDocument(StrictJsonDocument.Parse(json, limits));

    internal SceneDocument3D ParseDocument(JsonElement root)
    {
        JsonInput.Kind(root, JsonValueKind.Object, "$");
        if (root.TryGetProperty("radars", out _) || root.TryGetProperty("solver", out _))
            throw new RadarJsonException("$", "Загрузите исходную сцену, а не результат расчёта.");
        JsonInput.Expect(root, "mode", "3D", "$");
        string id = JsonInput.String(root, "sceneId", "$");
        var bounds = JsonInput.Object(root, "bounds", "$");
        var min = JsonInput.Object(bounds, "min", "$.bounds");
        var max = JsonInput.Object(bounds, "max", "$.bounds");
        double ground = JsonInput.Number(min, "z", "$.bounds.min");
        double? top = max.TryGetProperty("z", out var z) && z.ValueKind != JsonValueKind.Null
            ? JsonInput.Number(max, "z", "$.bounds.max") : null;
        SceneContract2D.ValidateConventions(root, ground, spatial: true);
        Rectangle2D rectangle;
        try
        {
            rectangle = new(JsonInput.Number(min, "x", "$.bounds.min"), JsonInput.Number(min, "y", "$.bounds.min"),
                JsonInput.Number(max, "x", "$.bounds.max"), JsonInput.Number(max, "y", "$.bounds.max"));
        }
        catch (ArgumentException error) { throw new RadarJsonException("$.bounds", error.Message, error); }
        var (roofs, obstacles) = SceneObjectsJson2D.ReadObjects(root, rectangle, spatial: true);
        static Building3D Convert(SceneObjectsJson2D.Item item) => new(item.Shape, item.Bottom, item.Height);
        try
        {
            var scene = new Scene3D(rectangle, Convert(roofs[0]), obstacles.Select(Convert), ground, top,
                roofs.Skip(1).Select(Convert));
            return new(scene, id, roofs[0].Shape.ObjectId!, root);
        }
        catch (ArgumentException error) { throw new RadarJsonException("$", error.Message, error); }
    }

    /// <summary>Синхронно загружает файл сцены.</summary>
    public SceneDocument3D Load(string path, JsonReadLimits? limits = null) =>
        LoadAsync(path, limits).GetAwaiter().GetResult();

    /// <summary>Загружает UTF-8 с ограничениями и проверяет отмену до и после разбора.</summary>
    public async Task<SceneDocument3D> LoadAsync(string path, JsonReadLimits? limits = null,
        CancellationToken cancellationToken = default)
    {
        string json = await JsonFiles.ReadAsync(path, limits, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        var result = Parse(json, limits);
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }
}
