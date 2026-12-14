using System.Text;
using System.Text.Json;

namespace RadarPlacement.Serialization.Internal;

/// <summary>Разбирает документ с ограничениями размера и глубины и отклоняет повторяющиеся ключи.</summary>
internal static class StrictJsonDocument
{
    /// <summary>Проверяет размер и глубину JSON, разбирает документ и возвращает самостоятельную копию его корня.</summary>
    internal static JsonElement Parse(string json, JsonReadLimits? limits)
    {
        ArgumentNullException.ThrowIfNull(json);
        var actual = limits ?? new();
        actual.Validate();
        if (Encoding.UTF8.GetByteCount(json) > actual.MaxBytes)
            throw new RadarJsonException("$", $"Размер JSON превышает {actual.MaxBytes} байт.");
        // BOM допускается для файлов, сохранённых редактором Windows, но не является частью JSON.
        if (json.Length > 0 && json[0] == '\uFEFF') json = json[1..];
        try
        {
            using var document = JsonDocument.Parse(json, new() { MaxDepth = actual.MaxDepth });
            CheckDuplicates(document.RootElement, "$");
            return document.RootElement.Clone(); // Документ можно освободить, клон живёт самостоятельно.
        }
        catch (JsonException exception)
        {
            throw new RadarJsonException(exception.Path ?? "$", "Некорректный JSON: " + exception.Message, exception);
        }
    }

    /// <summary>Рекурсивно проверяет уникальность имён в каждом объекте, включая объекты внутри массивов.</summary>
    private static void CheckDuplicates(JsonElement element, string path)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in element.EnumerateObject())
            {
                string childPath = path + "." + property.Name;
                if (!names.Add(property.Name))
                    throw new RadarJsonException(childPath, "Повторное имя свойства недопустимо.");
                CheckDuplicates(property.Value, childPath);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            int index = 0;
            foreach (var child in element.EnumerateArray()) CheckDuplicates(child, $"{path}[{index++}]");
        }
    }
}
