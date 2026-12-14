using RadarPlacement.Serialization;
namespace RadarPlacement.Features.Repositories;

/// <summary>Читает и сохраняет файлы с параметрами решателя через JSON-кодек.</summary>
public sealed class JsonSettingsRepository : ISettingsRepository
{
    private readonly SolverSettingsJson _json;

    public JsonSettingsRepository(SolverSettingsJson json)
    {
        _json = json;
    }

    /// <summary>Загружает параметры решателя из JSON-файла с поддержкой отмены.</summary>
    public Task<SolverSettings2D> LoadAsync(string path, CancellationToken cancellationToken) => _json.LoadAsync(path, cancellationToken: cancellationToken);

    /// <summary>Записывает параметры решателя в JSON с указанным правилом перезаписи.</summary>
    public Task SaveAsync(SolverSettings2D settings, string path, bool overwrite, CancellationToken cancellationToken) => _json.SaveAsync(settings, path, overwrite, cancellationToken);

    /// <summary>Проверяет наличие файла настроек по заданному пути.</summary>
    public bool Exists(string path) => File.Exists(path);
}
