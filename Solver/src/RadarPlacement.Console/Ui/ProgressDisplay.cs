using System.Diagnostics;
using RadarPlacement.Core;

namespace RadarPlacement.ConsoleApp;

/// <summary>
/// Выводит стадии и редкие обновления вместо строки на каждый узел поиска.
/// Реализует IProgress напрямую: Report выполняется синхронно, поэтому отложенные
/// сообщения не появятся после возвращения в меню, как это возможно с Progress&lt;T&gt;.
/// </summary>
internal sealed class ProgressDisplay : IProgress<SolverProgress2D>
{
    private readonly ConsoleUi _ui;

    internal ProgressDisplay(ConsoleUi ui)
    {
        _ui = ui;
    }

    private readonly Stopwatch _elapsed = Stopwatch.StartNew();
    private SolverPhase2D? _previous;
    private TimeSpan _lastReport;

    /// <summary>Обновляет строку прогресса при смене стадии и ограничивает частоту повторных сообщений.</summary>
    public void Report(SolverProgress2D progress)
    {
        TimeSpan now = _elapsed.Elapsed;
        if (progress.Phase == _previous && now - _lastReport < TimeSpan.FromSeconds(2)) return;
        _previous = progress.Phase;
        _lastReport = now;
        string text;
        switch (progress.Phase)
        {
            case SolverPhase2D.PreparingGrid:
                text = "Подготовка сетки наблюдения…";
                break;
            case SolverPhase2D.ComputingVisibility:
                double percent = 100.0 * progress.ProcessedCandidates / progress.TotalCandidates;
                text = $"Видимость: {progress.ProcessedCandidates}/{progress.TotalCandidates} позиций ({percent:F0}%).";
                break;
            // Доля просмотренных сочетаний неизвестна из-за отсечений. Процент завершения
            // поиска не выдумываем; лучшее покрытие до окончания — лишь нижняя оценка.
            case SolverPhase2D.Searching:
                text = $"Точный поиск: узлов {progress.VisitedSearchNodes:N0}; " +
                    $"лучшее покрытие — {progress.BestCoveredCellCount:N0} ячеек; прошло {now.TotalSeconds:F1} с.";
                break;
            case SolverPhase2D.Completed:
                text = $"Оптимум дискретной модели найден: {progress.BestCoveredCellCount:N0} ячеек.";
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(progress));
        }
        _ui.Progress("  " + text);
    }
}
