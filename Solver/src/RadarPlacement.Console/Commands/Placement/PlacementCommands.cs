using RadarPlacement.Features;
using RadarPlacement.Serialization;
namespace RadarPlacement.ConsoleApp;

/// <summary>Запрашивает выбор сцен и показывает события и итоги расчёта серии.</summary>
internal sealed class PlacementCommands : ConsoleFeature
{
    private readonly IPlacementService _placement;
    private readonly IResultService _results;
    private readonly SceneCommands _scenes;

    internal PlacementCommands(ConsoleContext context, IPlacementService placement, IResultService results, SceneCommands scenes)
        : base(context)
    {
        _placement = placement;
        _results = results;
        _scenes = scenes;
    }

    /// <summary>Запрашивает выбор сцен, запускает серию расчётов и выводит её итоги.</summary>
    internal async Task CalculateAsync()
    {
        var selected = _scenes.SelectScenes("Рассчитать");
        if (selected.Length == 0) return;
        _ui.BeginScreen("Расчёт сцен — Ctrl+C для отмены");
        using var operation = _cancellation.Begin();
        string runDirectory = _results.CreateRunDirectory();
        var settings = Session.Settings;
        _ui.Line("Результаты запуска: " + ConsoleUi.Safe(runDirectory));
        _ui.Line("Ctrl+C — отменить оставшуюся часть расчёта и вернуться в меню.");
        var summary = await _placement.CalculateAsync(selected, settings, runDirectory, new ProgressDisplay(_ui), ShowUpdate, operation.Token);
        _ui.Line($"Итог: рассчитано {summary.Calculated}, сохранено {summary.Saved}, ошибок {summary.Failed}" + (summary.Cancelled ? "; серия отменена." : "."));
    }

    /// <summary>Отображает этап обработки сцены, путь сохранения или причину сбоя.</summary>
    private void ShowUpdate(BatchUpdate update)
    {
        var entry = update.Entry;
        Session.CurrentScene = entry;
        switch (update.Stage)
        {
            case BatchStage.Started:
                _ui.Line($"[{update.Index + 1}/{update.Total}] Расчёт: {ConsoleUi.Safe(Path.GetFileName(entry.SourcePath))}"); break;
            case BatchStage.Calculated:
                if (entry.SpatialResult is { } spatial)
                {
                    _ui.Line($"  Объём покрытия: {ConsoleUi.Number(spatial.Coverage.CoveredVolume)} м³; " +
                        $"стоимость вышек: {spatial.TotalTowerCost:N2} ₽.");
                    break;
                }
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
