using System.Diagnostics;
using RadarPlacement.Core;
using RadarPlacement.Core.Models;
using RadarPlacement.Core.Results;
using RadarPlacement.Serialization;
namespace RadarPlacement.Features;

public interface IPlacementSolver
{
    RadarPlacementResult2D Solve(Scene2D scene, SolverSettings2D settings, IProgress<SolverProgress2D>? progress, CancellationToken token);
}
public sealed class PlacementSolver(IRadarPlacementSolver2D solver) : IPlacementSolver
{
    public RadarPlacementResult2D Solve(Scene2D scene, SolverSettings2D settings, IProgress<SolverProgress2D>? progress, CancellationToken token) =>
        solver.Solve(scene, settings.Radars, settings.Discretization, progress, token);
}
public enum BatchStage { Started, Calculated, Saved, Failed, Cancelled }
public sealed record BatchUpdate(BatchStage Stage, SceneEntry Entry, int Index, int Total, bool NewResultReady = false, Exception? Error = null);
public sealed record BatchSummary(int Calculated, int Saved, int Failed, bool Cancelled);
public sealed class PlacementService(IPlacementSolver solver, IResultSaver results) : IPlacementService
{
    public async Task<BatchSummary> CalculateAsync(SceneEntry[] entries, SolverSettings2D settings, string directory,
        IProgress<SolverProgress2D> progress, Action<BatchUpdate> notify, CancellationToken token)
    {
        SettingsValidator.Validate(settings);
        int calculated = 0, saved = 0, failed = 0;
        for (int i = 0; i < entries.Length; i++)
        {
            var entry = entries[i];
            bool ready = false;
            try
            {
                token.ThrowIfCancellationRequested();
                notify(new(BatchStage.Started, entry, i, entries.Length));
                await CalculateEntryAsync(entry, settings, progress, token);
                ready = true;
                calculated++;
                notify(new(BatchStage.Calculated, entry, i, entries.Length, ready));
                await results.SaveAsync(entry, directory, token);
                saved++;
                notify(new(BatchStage.Saved, entry, i, entries.Length, ready));
            }
            catch (OperationCanceledException)
            {
                entry.LastFailure = "Операция отменена пользователем.";
                notify(new(BatchStage.Cancelled, entry, i, entries.Length, ready));
                return new(calculated, saved, failed, true);
            }
            catch (Exception error) when (OperationErrors.IsExpected(error))
            {
                failed++;
                entry.LastFailure = error.Message;
                notify(new(BatchStage.Failed, entry, i, entries.Length, ready, error));
            }
        }
        return new(calculated, saved, failed, false);
    }

    private async Task CalculateEntryAsync(SceneEntry entry, SolverSettings2D settings,
        IProgress<SolverProgress2D> progress, CancellationToken token)
    {
        var watch = Stopwatch.StartNew();
        var result = await Task.Run(() => solver.Solve(entry.Document.Scene, settings, progress, token), token);
        entry.CompleteCalculation(result, watch.Elapsed);
    }
}
