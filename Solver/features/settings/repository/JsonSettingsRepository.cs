using RadarPlacement.Serialization;
namespace RadarPlacement.Features.Repositories;

public sealed class JsonSettingsRepository(SolverSettingsJson json) : ISettingsRepository
{
    public Task<SolverSettings2D> LoadAsync(string path, CancellationToken cancellationToken) => json.LoadAsync(path, cancellationToken: cancellationToken);
    public Task SaveAsync(SolverSettings2D settings, string path, bool overwrite, CancellationToken cancellationToken) => json.SaveAsync(settings, path, overwrite, cancellationToken);
    public bool Exists(string path) => File.Exists(path);
}
