using System.Text.Json;
using RadarPlacement.Core.Models;
using RadarPlacement.Serialization.Internal;

namespace RadarPlacement.Serialization;

/// <summary>
/// Читает планы генератора версий 1.0 и 1.1.
/// Неизвестные дополнительные поля сохраняет, известные ограничения проверяет строго.
/// </summary>
public sealed class SceneJsonReader2D
{
    /// <summary>Разбирает строку JSON и возвращает документ вместе с моделью ядра.</summary>
    public SceneDocument2D Parse(string json, JsonReadLimits? limits = null)
        => ParseDocument(StrictJsonDocument.Parse(json, limits));

    internal SceneDocument2D ParseDocument(JsonElement root)
    {
        JsonInput.Kind(root, JsonValueKind.Object, "$");
        if (root.TryGetProperty("radars", out _) || root.TryGetProperty("solver", out _))
            throw new RadarJsonException("$", "Это документ результата. Загрузите исходную сцену генератора.");
        JsonInput.Expect(root, "mode", "2D", "$");
        string sceneId = JsonInput.String(root, "sceneId", "$");
        SceneContract2D.ValidateConventions(root);
        var bounds = SceneGeometryJson2D.ReadBounds(root);
        var (roofs, obstacles) = SceneObjectsJson2D.ReadObjects(root, bounds, spatial: false);
        try
        {
            return new(new Scene2D(bounds, roofs[0].Shape, obstacles.Select(o => o.Shape),
                roofs.Skip(1).Select(o => o.Shape)), sceneId, roofs[0].Shape.ObjectId!, root);
        }
        catch (ArgumentException error)
        {
            throw new RadarJsonException(error.ParamName is { } p ? "$." + p : "$", error.Message, error);
        }
    }

    /// <summary>Синхронно читает UTF-8-файл. Для оконного приложения предпочтительнее LoadAsync.</summary>
    public SceneDocument2D Load(string path, JsonReadLimits? limits = null) =>
        LoadAsync(path, limits).GetAwaiter().GetResult();

    /// <summary>Асинхронно читает файл с ограничением размера и поддержкой отмены.</summary>
    public async Task<SceneDocument2D> LoadAsync(string path, JsonReadLimits? limits = null,
        CancellationToken cancellationToken = default)
    {
        string json = await JsonFiles.ReadAsync(path, limits, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        var result = Parse(json, limits);
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }
}
