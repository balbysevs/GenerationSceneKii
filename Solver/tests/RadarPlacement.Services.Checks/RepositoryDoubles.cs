using RadarPlacement.Features;
using RadarPlacement.Core.Geometry;
using RadarPlacement.Core.Models;
using RadarPlacement.Core.Results;
using RadarPlacement.Serialization;

sealed class Scenes : ISceneRepository
{
    public bool Fail { get; set; }
    public int Reads { get; private set; }

    /// <summary>Считает попытки чтения и возвращает тестовую сцену либо имитирует ошибку ввода.</summary>
    public Task<SceneSnapshot> LoadAsync(string path, CancellationToken cancellationToken)
    {
        Reads++;
        if (Fail) throw new IOException("read failed");
        return Task.FromResult(new SceneSnapshot(new Scene2D(new Rectangle2D(0, 0, 10, 10), new Rectangle2D(4, 4, 6, 6)), path));
    }

    /// <summary>Возвращает фиксированный список из одного тестового файла сцены.</summary>
    public IReadOnlyList<string> ListFiles(string directory) => new[] { "scene" };
}
sealed class SettingsStore : ISettingsRepository
{
    public SolverSettings2D Value { get; set; } = new();
    public int Writes { get; private set; }

    /// <summary>Сообщает об отсутствии тестового файла настроек.</summary>
    public bool Exists(string path) => false;

    /// <summary>Возвращает параметры, подготовленные в памяти для проверки.</summary>
    public Task<SolverSettings2D> LoadAsync(string path, CancellationToken cancellationToken) => Task.FromResult(Value);

    /// <summary>Учитывает попытку записи настроек для проверки вызова сервиса.</summary>
    public Task SaveAsync(SolverSettings2D settings, string path, bool overwrite, CancellationToken cancellationToken) { Writes++; return Task.CompletedTask; }
}
sealed class Results : IResultRepository
{
    public bool Fail { get; set; }

    /// <summary>Возвращает условный каталог для результатов тестового сеанса.</summary>
    public string CreateRunDirectory(string outputDirectory) => "virtual-run";

    /// <summary>Принимает путь каталога для тестового хранилища в памяти.</summary>
    public void ValidateDirectory(string path) { }

    /// <summary>Возвращает тестовый путь либо имитирует отмену или ошибку записи результата.</summary>
    public Task<string> SaveAsync(SceneSnapshot scene, RadarPlacementResult2D result, string sourcePath, int number, string directory, bool includeCoverageGrid, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (Fail) throw new IOException("write failed");
        return Task.FromResult(directory + "/" + number);
    }
}
