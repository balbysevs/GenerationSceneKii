namespace RadarPlacement.Features;

/// <summary>Путь и результат обработки одного файла при загрузке папки.</summary>
public sealed record SceneLoadUpdate(string Path, bool Added, Exception? Error = null);

/// <summary>Итоги загрузки папки с учётом добавленных сцен, дубликатов и ошибок.</summary>
public sealed record SceneLoadSummary(int Added, int Duplicates, int Errors, int Total);
