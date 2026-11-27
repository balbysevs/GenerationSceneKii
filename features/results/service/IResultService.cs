namespace RadarPlacement.Features;

/// <summary>Узкий контракт автосохранения для сценария расчёта.</summary>
public interface IResultSaver
{
    Task<string> SaveAsync(SceneEntry entry, string directory, CancellationToken token);
}

/// <summary>Управление экспортом и повторным сохранением результатов.</summary>
public interface IResultService : IResultSaver
{
    string CreateRunDirectory();
    void ToggleCoverageGrid();
    void SetDirectory(string path);
    Task<ResultSaveSummary> SaveManyAsync(SceneEntry[] entries, string directory,
        Action<ResultSaveUpdate> notify, CancellationToken token);
}
