using RadarPlacement.Features;
using RadarPlacement.Core;
using RadarPlacement.Core.Models;
using RadarPlacement.Core.Results;
using RadarPlacement.Serialization;

sealed class TestPlacementSolver : IPlacementSolver
{
    public bool Fail { get; set; }
    public bool FailFirst { get; set; }
    public int Calls { get; private set; }

    /// <summary>Учитывает вызов и запускает ядро либо воспроизводит настроенный сбой расчёта.</summary>
    public RadarPlacementResult2D Solve(Scene2D scene, SolverSettings2D settings, IProgress<SolverProgress2D>? progress, CancellationToken token)
    {
        Calls++;
        if (Fail || (FailFirst && Calls == 1)) throw new ArgumentException("solve failed");
        return new RadarPlacementSolver2D().Solve(scene, settings.Radars, settings.Discretization, progress, token);
    }
}
