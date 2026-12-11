using RadarPlacement.Core;
using RadarPlacement.Core.Geometry;
using RadarPlacement.Core.Models;
using RadarPlacement.Features;
using RadarPlacement.Serialization;
using static ConsoleFixtures;

internal static partial class DependencyInjectionChecks
{
    private sealed class Scenes(ApplicationSession session) : ISceneService
    {
        public int Added { get; private set; }
        public Task<bool> AddAsync(string path, CancellationToken token)
        {
            Added++;
            var scene = new Scene2D(new Rectangle2D(0, 0, 10, 10), new Rectangle2D(4, 4, 6, 6));
            session.AddScene(new SceneEntry(path, new SceneSnapshot(scene, "injected-scene")));
            return Task.FromResult(true);
        }
        public Task<SceneLoadSummary> LoadDirectoryAsync(string directory, Action<SceneLoadUpdate> notify, CancellationToken token) =>
            throw new NotSupportedException();
        public void Remove(IEnumerable<SceneEntry> entries) => throw new NotSupportedException();
    }

    private sealed class Settings : ISettingsService
    {
        public SolverSettings2D Value { get; } = new() { Radars = new() { RadarCount = 2, Radius = 4000 } };
        public int Loads { get; private set; }
        public int Saves { get; private set; }
        public int ExistenceChecks { get; private set; }
        public Task<SolverSettings2D> LoadAsync(string path, CancellationToken cancellationToken)
        {
            Loads++;
            return Task.FromResult(Value);
        }
        public Task SaveAsync(SolverSettings2D settings, string path, bool overwrite, CancellationToken cancellationToken)
        {
            Require(settings == Value, "При сохранении потеряны загруженные настройки.");
            Saves++;
            return Task.CompletedTask;
        }
        public bool Exists(string path) { ExistenceChecks++; return false; }
    }

    private sealed class Results : IResultService
    {
        public int Directories { get; private set; }
        public string CreateRunDirectory() { Directories++; return "in-memory-run"; }
        public void ToggleCoverageGrid() => throw new NotSupportedException();
        public void SetDirectory(string path) => throw new NotSupportedException();
        public Task<string> SaveAsync(SceneEntry entry, string directory, CancellationToken token) => throw new NotSupportedException();
        public Task<ResultSaveSummary> SaveManyAsync(SceneEntry[] entries, string directory, Action<ResultSaveUpdate> notify,
            CancellationToken token) => throw new NotSupportedException();
    }

    private sealed class Placement : IPlacementService
    {
        public int Calls { get; private set; }
        public SceneEntry? Entry { get; private set; }
        public SolverSettings2D? Settings { get; private set; }
        public string? Directory { get; private set; }
        public CancellationToken Token { get; private set; }
        public Task<BatchSummary> CalculateAsync(SceneEntry[] entries, SolverSettings2D settings, string directory,
            IProgress<SolverProgress2D> progress, Action<BatchUpdate> notify, CancellationToken token)
        {
            Calls++;
            Entry = entries.Single();
            Settings = settings;
            Directory = directory;
            Token = token;
            return Task.FromResult(new BatchSummary(0, 0, 0, false));
        }
    }
}
