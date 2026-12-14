namespace RadarPlacement.Features;

/// <summary>Сценарии загрузки и удаления сцен для любого интерфейса приложения.</summary>
public interface ISceneService
{
    /// <summary>Загружает сцену в сеанс и возвращает false, если этот путь уже есть в списке.</summary>
    Task<bool> AddAsync(string path, CancellationToken token);

    /// <summary>Добавляет сцены из каталога и сообщает о загруженных файлах, дублях и ошибках.</summary>
    Task<SceneLoadSummary> LoadDirectoryAsync(string directory, Action<SceneLoadUpdate> notify, CancellationToken token);

    /// <summary>Убирает выбранные сцены из списка сеанса.</summary>
    void Remove(IEnumerable<SceneEntry> entries);
}
