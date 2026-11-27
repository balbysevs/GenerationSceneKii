using RadarPlacement.Serialization;

namespace RadarPlacement.Features;

public interface ISettingsService
{
    Task<SolverSettings2D> LoadAsync(string path, CancellationToken cancellationToken);
    Task SaveAsync(SolverSettings2D settings, string path, bool overwrite, CancellationToken cancellationToken);
    bool Exists(string path);
}
