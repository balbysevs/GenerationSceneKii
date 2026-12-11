using RadarPlacement.Core;

sealed class IgnoreProgress : IProgress<SolverProgress2D> { public void Report(SolverProgress2D value) { } }
