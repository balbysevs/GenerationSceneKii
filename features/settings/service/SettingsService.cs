using RadarPlacement.Serialization;
namespace RadarPlacement.Features;

public interface ISettingsRepository
{
    Task<SolverSettings2D> LoadAsync(string path, CancellationToken cancellationToken);
    Task SaveAsync(SolverSettings2D settings, string path, bool overwrite, CancellationToken cancellationToken);
    bool Exists(string path);
}
public sealed class SettingsService(ISettingsRepository repository) : ISettingsService
{
    public async Task<SolverSettings2D> LoadAsync(string path, CancellationToken cancellationToken)
    {
        var settings = await repository.LoadAsync(path, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        SettingsValidator.Validate(settings);
        return settings;
    }
    public Task SaveAsync(SolverSettings2D settings, string path, bool overwrite, CancellationToken cancellationToken)
    {
        SettingsValidator.Validate(settings);
        return repository.SaveAsync(settings, path, overwrite, cancellationToken);
    }
    public bool Exists(string path) => repository.Exists(path);
}
