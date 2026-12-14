namespace RadarPlacement.Features;

/// <summary>Состояние сохранения одной сцены, включая ошибку записи.</summary>
public sealed record ResultSaveUpdate(SceneEntry Entry, bool Saved, Exception? Error = null);

/// <summary>Счётчики успешных и неудачных записей серии.</summary>
public sealed record ResultSaveSummary(int Saved, int Failed);
