namespace RadarPlacement.Features;

/// <summary>Сценарии загрузки и удаления сцен для любого интерфейса приложения.</summary>
public interface ISceneService
{
    Task<bool> AddAsync(string path, CancellationToken token);
    Task<SceneLoadSummary> LoadDirectoryAsync(string directory, Action<SceneLoadUpdate> notify, CancellationToken token);
    void Remove(IEnumerable<SceneEntry> entries);
}
