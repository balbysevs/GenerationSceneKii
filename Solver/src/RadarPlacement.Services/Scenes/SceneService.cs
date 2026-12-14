namespace RadarPlacement.Features;

/// <summary>Загружает сцены в сеанс и управляет списком загруженных файлов.</summary>
public sealed class SceneService : ISceneService
{
    private readonly ISceneRepository _repository;
    private readonly ApplicationSession _session;

    public SceneService(ISceneRepository repository, ApplicationSession session)
    {
        _repository = repository;
        _session = session;
    }

    /// <summary>Загружает и добавляет сцену по новому пути, возвращая false при повторном выборе того же файла.</summary>
    public async Task<bool> AddAsync(string path, CancellationToken token)
    {
        if (_session.FindScene(path) is not null) return false;
        var document = await _repository.LoadAsync(path, token);
        token.ThrowIfCancellationRequested();
        var entry = new SceneEntry(path, document);
        _session.AddScene(entry);
        return true;
    }

    /// <summary>Обрабатывает JSON-файлы каталога по очереди и подсчитывает добавленные сцены, дубли и ошибки.</summary>
    public async Task<SceneLoadSummary> LoadDirectoryAsync(string directory, Action<SceneLoadUpdate> notify, CancellationToken token)
    {
        var files = _repository.ListFiles(directory);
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

    /// <summary>Удаляет записи из списка загруженных сцен сеанса.</summary>
    public void Remove(IEnumerable<SceneEntry> entries) => _session.RemoveScenes(entries);
}
