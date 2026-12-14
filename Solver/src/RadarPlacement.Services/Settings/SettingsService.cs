using RadarPlacement.Serialization;

namespace RadarPlacement.Features;

/// <summary>Проверяет параметры приложения при загрузке и перед сохранением.</summary>
public sealed class SettingsService : ISettingsService
{
    private readonly ISettingsRepository _repository;

    public SettingsService(ISettingsRepository repository)
    {
        _repository = repository;
    }

    /// <summary>Загружает параметры и проверяет их перед передачей вызывающему коду.</summary>
    public async Task<SolverSettings2D> LoadAsync(string path, CancellationToken cancellationToken)
    {
        var settings = await _repository.LoadAsync(path, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        SettingsValidator.Validate(settings);
        return settings;
    }

    /// <summary>Проверяет настройки приложения перед записью через репозиторий.</summary>
    public Task SaveAsync(SolverSettings2D settings, string path, bool overwrite, CancellationToken cancellationToken)
    {
        SettingsValidator.Validate(settings);
        return _repository.SaveAsync(settings, path, overwrite, cancellationToken);
    }

    /// <summary>Проверяет через репозиторий наличие файла настроек.</summary>
    public bool Exists(string path) => _repository.Exists(path);
}
