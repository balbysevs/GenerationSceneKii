using RadarPlacement.Features;
using RadarPlacement.Core.Geometry;
using RadarPlacement.Core.Models;
using RadarPlacement.Serialization;

internal static class ServiceFixtures
{
    internal static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    internal static async Task Throws<T>(Func<Task> run) where T : Exception
    {
        try { await run(); } catch (T) { return; }
        throw new InvalidOperationException("Ожидалось " + typeof(T).Name);
    }

    internal static SceneSnapshot Snapshot(string id = "scene") => new(new Scene2D(new Rectangle2D(0, 0, 10, 10), new Rectangle2D(4, 4, 6, 6)), id);
    internal static SolverSettings2D Settings() => new() { Discretization = new() { CandidateStep = 5, CoverageStep = 5 } };
    internal static ApplicationSession Session() => new(Environment.CurrentDirectory);
    internal static SceneEntry Entry(ApplicationSession session, string id = "scene")
    {
        var entry = new SceneEntry(id, Snapshot(id));
        session.AddScene(entry);
        return entry;
    }

    internal static Task<BatchSummary> Run(IPlacementService service, SceneEntry[] entries, Action<BatchUpdate>? notify = null, CancellationToken token = default) =>
        service.CalculateAsync(entries, Settings(), "virtual-run", new IgnoreProgress(), notify ?? (_ => { }), token);
}
