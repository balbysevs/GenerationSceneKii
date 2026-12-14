namespace RadarPlacement.Features;

/// <summary>Сохраняет рассчитанные сцены и управляет параметрами экспорта сеанса.</summary>
public sealed class ResultService : IResultService
{
    private readonly IResultRepository _repository;
    private readonly ApplicationSession _session;

    public ResultService(IResultRepository repository, ApplicationSession session)
    {
        _repository = repository;
        _session = session;
    }

    /// <summary>Создаёт папку запуска в текущем каталоге результатов сеанса.</summary>
    public string CreateRunDirectory() => _repository.CreateRunDirectory(_session.OutputDirectory);

    /// <summary>Переключает сохранение битовых карт покрытия в настройках сеанса.</summary>
    public void ToggleCoverageGrid() => _session.IncludeCoverageGrid = !_session.IncludeCoverageGrid;

    /// <summary>Проверяет путь через репозиторий и назначает его каталогом результатов.</summary>
    public void SetDirectory(string path)
    {
        _repository.ValidateDirectory(path);
        _session.OutputDirectory = path;
    }

    /// <summary>Сохраняет готовые расчёты по очереди и сообщает об успехе или ошибке для каждой сцены.</summary>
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

    /// <summary>Записывает текущий результат сцены и запоминает путь после успешного сохранения.</summary>
    public async Task<string> SaveAsync(SceneEntry entry, string directory, CancellationToken token)
    {
        var spatial = entry.SpatialResult;
        if (spatial is not null)
        {
            string spatialPath = await _repository.SaveAsync(entry.Document, spatial, entry.SourcePath,
                _session.GetSceneNumber(entry), directory, _session.IncludeCoverageGrid, token);
            entry.SavedPath = spatialPath;
            return spatialPath;
        }
        var result = entry.Result ?? throw new InvalidOperationException("Сцена ещё не рассчитана.");
        string saved = await _repository.SaveAsync(entry.Document, result, entry.SourcePath,
            _session.GetSceneNumber(entry), directory, _session.IncludeCoverageGrid, token);
        entry.SavedPath = saved;
        return saved;
    }
}
