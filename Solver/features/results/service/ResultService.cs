using RadarPlacement.Core.Results;
namespace RadarPlacement.Features;

public sealed record ResultSaveUpdate(SceneEntry Entry, bool Saved, Exception? Error = null);
public sealed record ResultSaveSummary(int Saved, int Failed);
public interface IResultRepository
{
    string CreateRunDirectory(string outputDirectory);
    void ValidateDirectory(string path);
    Task<string> SaveAsync(SceneSnapshot scene, RadarPlacementResult2D result, string sourcePath, int number,
        string directory, bool includeCoverageGrid, CancellationToken cancellationToken);
}
public sealed class ResultService(IResultRepository repository, ApplicationSession session) : IResultService
{
    public string CreateRunDirectory() => repository.CreateRunDirectory(session.OutputDirectory);
    public void ToggleCoverageGrid() => session.IncludeCoverageGrid = !session.IncludeCoverageGrid;
    public void SetDirectory(string path) { repository.ValidateDirectory(path); session.OutputDirectory = path; }
    public async Task<ResultSaveSummary> SaveManyAsync(SceneEntry[] entries, string directory,
        Action<ResultSaveUpdate> notify, CancellationToken token)
    {
        int saved = 0, failed = 0;
        foreach (var entry in entries)
        {
            token.ThrowIfCancellationRequested();
            notify(new(entry, false));
            try
            {
                await SaveAsync(entry, directory, token);
                saved++;
                notify(new(entry, true));
            }
            catch (Exception error) when (OperationErrors.IsExpected(error))
            {
                failed++;
                notify(new(entry, false, error));
            }
        }
        return new(saved, failed);
    }
    public async Task<string> SaveAsync(SceneEntry entry, string directory, CancellationToken token)
    {
        var result = entry.Result ?? throw new InvalidOperationException("Сцена ещё не рассчитана.");
        string saved = await repository.SaveAsync(entry.Document, result, entry.SourcePath,
            session.GetSceneNumber(entry), directory, session.IncludeCoverageGrid, token);
        entry.SavedPath = saved;
        return saved;
    }
}
