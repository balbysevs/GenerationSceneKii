namespace RadarPlacement.Features;

/// <summary>Узкий контракт автосохранения для сценария расчёта.</summary>
public interface IResultSaver
{
    /// <summary>Сохраняет готовый расчёт одной сцены и возвращает путь к результату.</summary>
    Task<string> SaveAsync(SceneEntry entry, string directory, CancellationToken token);
}

/// <summary>Управление экспортом и повторным сохранением результатов.</summary>
public interface IResultService : IResultSaver
{
    /// <summary>Создаёт папку очередного запуска внутри выбранного каталога результатов.</summary>
    string CreateRunDirectory();

    /// <summary>Переключает включение подробных карт покрытия в последующие выгрузки JSON.</summary>
    void ToggleCoverageGrid();

    /// <summary>Проверяет и назначает каталог для следующих сохранений.</summary>
    void SetDirectory(string path);

    /// <summary>Сохраняет результаты выбранных сцен и возвращает число успешных записей и ошибок.</summary>
    Task<ResultSaveSummary> SaveManyAsync(SceneEntry[] entries, string directory,
        Action<ResultSaveUpdate> notify, CancellationToken token);
}
