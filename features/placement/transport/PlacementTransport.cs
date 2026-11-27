using RadarPlacement.Features;
using RadarPlacement.Serialization;
namespace RadarPlacement.ConsoleApp;

internal sealed class PlacementTransport(ConsoleContext context, IPlacementService placement, IResultService results, SceneTransport scenes) : ConsoleFeature(context)
{
    internal async Task CalculateAsync()
    {
        var selected = scenes.SelectScenes("Рассчитать");
        if (selected.Length == 0) return;
        _ui.BeginScreen("Расчёт сцен — Ctrl+C для отмены");
        using var operation = _cancellation.Begin();
        string runDirectory = results.CreateRunDirectory();
        var settings = Session.Settings;
        _ui.Line("Результаты запуска: " + ConsoleUi.Safe(runDirectory));
        _ui.Line("Ctrl+C — отменить оставшуюся часть расчёта и вернуться в меню.");
        var summary = await placement.CalculateAsync(selected, settings, runDirectory, new ProgressDisplay(_ui), ShowUpdate, operation.Token);
        _ui.Line($"Итог: рассчитано {summary.Calculated}, сохранено {summary.Saved}, ошибок {summary.Failed}" + (summary.Cancelled ? "; серия отменена." : "."));
    }

    private void ShowUpdate(BatchUpdate update)
    {
        var entry = update.Entry;
        Session.CurrentScene = entry;
        switch (update.Stage)
        {
            case BatchStage.Started:
                _ui.Line($"[{update.Index + 1}/{update.Total}] Расчёт: {ConsoleUi.Safe(Path.GetFileName(entry.SourcePath))}"); break;
            case BatchStage.Calculated:
                var result = entry.Result!;
                _ui.Line($"  Покрытие: {ConsoleUi.Number(result.Coverage.CoveredArea)} м²; {ConsoleUi.Percentage(result.Coverage.CoveragePercent)}; " +
                    $"время расчёта: {entry.CalculationTime.TotalSeconds.ToString("F2", ConsoleUi.Russian)} с."); break;
            case BatchStage.Saved: _ui.Line("  Сохранено: " + ConsoleUi.Safe(entry.SavedPath!)); break;
            case BatchStage.Cancelled:
                _ui.Line(update.NewResultReady
                    ? "Расчёт завершён, сохранение отменено. Результат остался в памяти: его можно сохранить через пункт 6."
                    : "Расчёт отменён. Ранее готовый результат этой сцены, если он был, остаётся доступен."); break;
            case BatchStage.Failed:
                _ui.Line((update.NewResultReady ? "Расчёт готов, но не сохранён: " : "Ошибка расчёта: ") + ConsoleUi.Safe(update.Error!.Message));
                if (update.NewResultReady) _ui.Line("Результат остался в памяти. Измените папку и сохраните его через пункт 6."); break;
        }
    }
}
