using RadarPlacement.Features;
using RadarPlacement.Core.Geometry;
using RadarPlacement.Core.Models;
using RadarPlacement.Core.Results;
using RadarPlacement.Serialization;

sealed class Scenes : ISceneRepository
{
    public bool Fail { get; set; }
    public int Reads { get; private set; }
    public Task<SceneSnapshot> LoadAsync(string path, CancellationToken cancellationToken)
    {
        Reads++;
        if (Fail) throw new IOException("read failed");
        return Task.FromResult(new SceneSnapshot(new Scene2D(new Rectangle2D(0, 0, 10, 10), new Rectangle2D(4, 4, 6, 6)), path));
    }
    public IReadOnlyList<string> ListFiles(string directory) => ["scene"];
}
sealed class SettingsStore : ISettingsRepository
{
    public SolverSettings2D Value { get; set; } = new();
    public int Writes { get; private set; }
    public bool Exists(string path) => false;
    public Task<SolverSettings2D> LoadAsync(string path, CancellationToken cancellationToken) => Task.FromResult(Value);
    public Task SaveAsync(SolverSettings2D settings, string path, bool overwrite, CancellationToken cancellationToken) { Writes++; return Task.CompletedTask; }
}
sealed class Results : IResultRepository
{
    public bool Fail { get; set; }
    public string CreateRunDirectory(string outputDirectory) => "virtual-run";
    public void ValidateDirectory(string path) { }
    public Task<string> SaveAsync(SceneSnapshot scene, RadarPlacementResult2D result, string sourcePath, int number, string directory, bool includeCoverageGrid, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (Fail) throw new IOException("write failed");
        return Task.FromResult(directory + "/" + number);
    }
}
