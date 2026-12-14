namespace RadarPlacement.Features;

/// <summary>Чтение снимков сцены и поиск доступных файлов в каталоге.</summary>
public interface ISceneRepository
{
    /// <summary>Читает файл сцены и возвращает снимок с геометрией и идентификатором.</summary>
    Task<SceneSnapshot> LoadAsync(string path, CancellationToken cancellationToken);

    /// <summary>Перечисляет доступные файлы сцен в указанном каталоге.</summary>
    IReadOnlyList<string> ListFiles(string directory);
}
