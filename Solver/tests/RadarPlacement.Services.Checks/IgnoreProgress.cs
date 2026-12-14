using RadarPlacement.Core;

sealed class IgnoreProgress : IProgress<SolverProgress2D>
{
    /// <summary>Принимает отчёт о прогрессе в проверках, которые оценивают только результат операции.</summary>
    public void Report(SolverProgress2D value) { }
}
