using RadarPlacement.Core;

internal sealed class InlineProgress(Action<SolverProgress2D> report) : IProgress<SolverProgress2D>
{
    public void Report(SolverProgress2D value) => report(value);
}
