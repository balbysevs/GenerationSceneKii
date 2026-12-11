namespace RadarPlacement.Features;

public sealed record SceneLoadUpdate(string Path, bool Added, Exception? Error = null);
public sealed record SceneLoadSummary(int Added, int Duplicates, int Errors, int Total);
public sealed class SceneService(ISceneRepository repository, ApplicationSession session) : ISceneService
{
    public async Task<bool> AddAsync(string path, CancellationToken token)
    {
        if (session.FindScene(path) is not null) return false;
        var document = await repository.LoadAsync(path, token);
        token.ThrowIfCancellationRequested();
        var entry = new SceneEntry(path, document);
        session.AddScene(entry);
        return true;
    }
    public async Task<SceneLoadSummary> LoadDirectoryAsync(string directory, Action<SceneLoadUpdate> notify, CancellationToken token)
    {
        var files = repository.ListFiles(directory);
        int added = 0, duplicates = 0, errors = 0;
        foreach (var path in files)
        {
            token.ThrowIfCancellationRequested();
            try
            {
                bool loaded = await AddAsync(path, token);
                if (loaded) added++; else duplicates++;
                notify(new(path, loaded));
            }
            catch (Exception error) when (OperationErrors.IsExpected(error))
            {
                errors++;
                notify(new(path, false, error));
            }
        }
        return new(added, duplicates, errors, files.Count);
    }
    public void Remove(IEnumerable<SceneEntry> entries) => session.RemoveScenes(entries);
}
