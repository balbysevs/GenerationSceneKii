namespace RadarPlacement.Serialization;

/// <summary>Ограничения входного документа, проверяемые до создания больших моделей.</summary>
public sealed record JsonReadLimits
{
    /// <summary>Максимальный размер UTF-8-документа, по умолчанию 128 МиБ.</summary>
    public int MaxBytes { get; init; } = 128 * 1024 * 1024;

    /// <summary>Максимальная глубина вложенности JSON, по умолчанию 64 уровня.</summary>
    public int MaxDepth { get; init; } = 64;

    /// <summary>Проверяет допустимость пределов размера и глубины входного JSON.</summary>
    internal void Validate()
    {
        if (MaxBytes < 1) throw new ArgumentOutOfRangeException(nameof(MaxBytes));
        if (MaxDepth is < 1 or > 256) throw new ArgumentOutOfRangeException(nameof(MaxDepth));
    }
}
