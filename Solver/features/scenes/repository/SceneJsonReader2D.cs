using System.Text.Json;
using RadarPlacement.Core.Models;
using RadarPlacement.Serialization.Internal;

namespace RadarPlacement.Serialization;

/// <summary>
/// Читает формат экспорта генератора schemaVersion 1.0: один КИИ, режим 2D,
/// прямоугольники вдоль осей, без внутренних контуров. Не использует код первой команды.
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
        JsonInput.Expect(root, "schemaVersion", "1.0", "$");
        JsonInput.Expect(root, "mode", "2D", "$");
        string sceneId = JsonInput.String(root, "sceneId", "$");
        SceneContract2D.ValidateConventions(root);
        var bounds = SceneGeometryJson2D.ReadBounds(root);
        var (kii, kiiId, obstacles) = SceneObjectsJson2D.ReadObjects(root, bounds);
        SceneContract2D.ValidatePlacement(root, kiiId);
        return new(new Scene2D(bounds, kii, obstacles), sceneId, kiiId, root);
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
