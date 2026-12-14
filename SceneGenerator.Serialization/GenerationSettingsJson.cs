using System.Text.Json;
using System.Text.Json.Serialization;
using SceneGenerator.Core.Configuration;
using SceneGenerator.Core.Models;

namespace SceneGenerator.Serialization;

internal static class GenerationSettingsJson
{
    internal static JsonSerializerOptions Options { get; } = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        WriteIndented = true,
        Converters = { new SceneModeConverter() }
    };

    internal static GenerationSettings? Read(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;
        if (root.ValueKind == JsonValueKind.Null)
            return null;

        // В .NET 8 сериализатор подставляет значения по умолчанию для пропущенных
        // аргументов конструктора. Размеры и диапазоны должны быть заданы явно.
        ValidateSize(RequireObject(root, "sceneSize", "$"), "$.sceneSize");
        ValidateSize(RequireObject(root, "kiiSize", "$"), "$.kiiSize");
        JsonElement obstacleSizes = RequireObject(root, "obstacleSizes", "$");
        foreach (string axis in new[] { "length", "width", "height" })
        {
            string path = "$.obstacleSizes." + axis;
            JsonElement range = RequireObject(obstacleSizes, axis, "$.obstacleSizes");
            RequireProperty(range, "min", path);
            RequireProperty(range, "max", path);
        }

        return root.Deserialize<GenerationSettings>(Options);
    }

    private static void ValidateSize(JsonElement size, string path)
    {
        RequireProperty(size, "length", path);
        RequireProperty(size, "width", path);
        RequireProperty(size, "height", path);
    }

    private static JsonElement RequireObject(JsonElement parent, string name, string parentPath)
    {
        JsonElement value = RequireProperty(parent, name, parentPath);
        if (value.ValueKind != JsonValueKind.Object)
            throw new JsonException("Ожидается объект JSON.", parentPath + "." + name, null, null);
        return value;
    }

    private static JsonElement RequireProperty(JsonElement parent, string name, string parentPath)
    {
        if (parent.ValueKind != JsonValueKind.Object)
            throw new JsonException("Ожидается объект JSON.", parentPath, null, null);
        if (!parent.TryGetProperty(name, out JsonElement value))
            throw new JsonException("Не задано обязательное поле.", parentPath + "." + name, null, null);
        return value;
    }

    private sealed class SceneModeConverter : JsonConverter<SceneMode>
    {
        /// <summary>Читает режим сцены из строкового значения JSON 2D или 3D.</summary>
        public override SceneMode Read(ref Utf8JsonReader reader, Type typeToConvert,
            JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.String)
            {
                throw new JsonException("Режим должен быть строкой: 2D или 3D.");
            }

            return reader.GetString() switch
            {
                "2D" => SceneMode.TwoD,
                "3D" => SceneMode.ThreeD,
                _ => throw new JsonException("Допустимые режимы: 2D и 3D.")
            };
        }

        /// <summary>Записывает режим сцены в JSON как строку 2D или 3D.</summary>
        public override void Write(Utf8JsonWriter writer, SceneMode value,
            JsonSerializerOptions options)
        {
            writer.WriteStringValue(value switch
            {
                SceneMode.TwoD => "2D",
                SceneMode.ThreeD => "3D",
                _ => throw new JsonException("Неизвестный режим сцены.")
            });
        }
    }
}
