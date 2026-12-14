using RadarPlacement.Core;

/// <summary>Передаёт отчёты о прогрессе обработчику в потоке теста.</summary>
internal sealed class InlineProgress : IProgress<SolverProgress2D>
{
    private readonly Action<SolverProgress2D> _report;

    internal InlineProgress(Action<SolverProgress2D> report)
    {
        _report = report;
    }

    /// <summary>Синхронно передаёт отчёт о прогрессе обработчику теста.</summary>
    public void Report(SolverProgress2D value) => _report(value);
}
