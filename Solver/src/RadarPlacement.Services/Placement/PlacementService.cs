using System.Diagnostics;
using RadarPlacement.Core;
using RadarPlacement.Serialization;

namespace RadarPlacement.Features;

/// <summary>Управляет расчётом серии сцен и сохранением каждого готового результата.</summary>
public sealed class PlacementService : IPlacementService
{
    private readonly IPlacementSolver _solver;
    private readonly IResultSaver _results;

    public PlacementService(IPlacementSolver solver, IResultSaver results)
    {
        _solver = solver;
        _results = results;
    }

    /// <summary>Последовательно рассчитывает и сохраняет сцены, сообщая о ходе серии и сбоях отдельных сцен.</summary>
    public async Task<BatchSummary> CalculateAsync(SceneEntry[] entries, SolverSettings2D settings, string directory,
        IProgress<SolverProgress2D> progress, Action<BatchUpdate> notify, CancellationToken token)
    {
        SettingsValidator.Validate(settings);
        int calculated = 0;
        int saved = 0;
        int failed = 0;
        for (int i = 0; i < entries.Length; i++)
        {
            var entry = entries[i];
            bool ready = false;
            try
            {
                token.ThrowIfCancellationRequested();
                notify(new BatchUpdate(BatchStage.Started, entry, i, entries.Length));
                await CalculateEntryAsync(entry, settings, progress, token);
                ready = true;
                calculated++;
                notify(new BatchUpdate(BatchStage.Calculated, entry, i, entries.Length, ready));
                await _results.SaveAsync(entry, directory, token);
                saved++;
                notify(new BatchUpdate(BatchStage.Saved, entry, i, entries.Length, ready));
            }
            catch (OperationCanceledException)
            {
                entry.LastFailure = "Операция отменена пользователем.";
                notify(new BatchUpdate(BatchStage.Cancelled, entry, i, entries.Length, ready));
                return new BatchSummary(calculated, saved, failed, true);
            }
            catch (Exception error) when (OperationErrors.IsExpected(error))
            {
                failed++;
                entry.LastFailure = error.Message;
                notify(new BatchUpdate(BatchStage.Failed, entry, i, entries.Length, ready, error));
            }
        }
        return new BatchSummary(calculated, saved, failed, false);
    }

    /// <summary>Выполняет расчёт одной сцены в фоновом потоке и записывает готовый результат вместе с длительностью.</summary>
    private async Task CalculateEntryAsync(SceneEntry entry, SolverSettings2D settings,
        IProgress<SolverProgress2D> progress, CancellationToken token)
    {
        var watch = Stopwatch.StartNew();
        var spatial = entry.Document.SpatialScene;
        if (spatial is not null)
        {
            var spatialResult = await Task.Run(() => _solver.Solve(spatial, settings, progress, token), token);
            entry.CompleteCalculation(spatialResult, watch.Elapsed);
            return;
        }
        var result = await Task.Run(() => _solver.Solve(entry.Document.Scene, settings, progress, token), token);
        entry.CompleteCalculation(result, watch.Elapsed);
    }
}
