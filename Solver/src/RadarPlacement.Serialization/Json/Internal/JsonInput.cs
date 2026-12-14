using System.Text.Json;

namespace RadarPlacement.Serialization.Internal;

/// <summary>Читает поля JSON и указывает путь к полю при ошибке формата.</summary>
internal static class JsonInput
{
    /// <summary>Проверяет тип узла JSON и возвращает этот узел для дальнейшего чтения.</summary>
    internal static JsonElement Kind(JsonElement value, JsonValueKind kind, string path)
    {
        if (value.ValueKind != kind) throw new RadarJsonException(path, $"Ожидался тип {kind}.");
        return value;
    }

    /// <summary>Извлекает обязательное поле объекта и указывает его путь при отсутствии.</summary>
    internal static JsonElement Required(JsonElement parent, string name, string path)
    {
        Kind(parent, JsonValueKind.Object, path);
        if (!parent.TryGetProperty(name, out var value))
            throw new RadarJsonException(path + "." + name, "Обязательное поле отсутствует.");
        return value;
    }

    /// <summary>Читает обязательное поле типа «объект».</summary>
    internal static JsonElement Object(JsonElement parent, string name, string path) =>
        Kind(Required(parent, name, path), JsonValueKind.Object, path + "." + name);

    /// <summary>Читает обязательное поле типа «массив».</summary>
    internal static JsonElement Array(JsonElement parent, string name, string path) =>
        Kind(Required(parent, name, path), JsonValueKind.Array, path + "." + name);

    /// <summary>Извлекает обязательную строку и отклоняет пустое значение или одни пробелы.</summary>
    internal static string String(JsonElement parent, string name, string path)
    {
        string? text = Kind(Required(parent, name, path), JsonValueKind.String, path + "." + name).GetString();
        if (string.IsNullOrWhiteSpace(text)) throw new RadarJsonException(path + "." + name, "Строка не должна быть пустой.");
        return text;
    }

    /// <summary>Сверяет строковое поле с ожидаемым значением формата.</summary>
    internal static void Expect(JsonElement parent, string name, string expected, string path)
    {
        if (String(parent, name, path) != expected)
            throw new RadarJsonException(path + "." + name, $"Поддерживается только значение '{expected}'.");
    }

    /// <summary>Читает конечное число из числового поля JSON.</summary>
    internal static double Number(JsonElement parent, string name, string path)
    {
        var element = Required(parent, name, path);
        if (element.ValueKind != JsonValueKind.Number || !element.TryGetDouble(out double value) || !double.IsFinite(value))
            throw new RadarJsonException(path + "." + name, "Требуется конечное число JSON, а не строка.");
        return value;
    }

    /// <summary>Читает целое число в пределах Int64.</summary>
    internal static long Integer(JsonElement parent, string name, string path)
    {
        var element = Required(parent, name, path);
        if (element.ValueKind != JsonValueKind.Number || !element.TryGetInt64(out long value))
            throw new RadarJsonException(path + "." + name, "Требуется целое число в диапазоне Int64.");
        return value;
    }

    /// <summary>Проверяет нулевую высоту или отметку, требуемую форматом 2D.</summary>
    internal static void Zero(JsonElement parent, string name, string path)
    {
        if (Number(parent, name, path) != 0)
            throw new RadarJsonException(path + "." + name, "В режиме 2D отметки и высоты должны быть равны нулю.");
    }

    /// <summary>Проверяет имена свойств объекта по списку разрешённых полей.</summary>
    internal static void OnlyProperties(JsonElement value, string path, params string[] allowed)
    {
        Kind(value, JsonValueKind.Object, path);
        foreach (var property in value.EnumerateObject())
            if (!allowed.Contains(property.Name, StringComparer.Ordinal))
                throw new RadarJsonException(path + "." + property.Name, "Неизвестная настройка; проверьте написание имени.");
    }
}
