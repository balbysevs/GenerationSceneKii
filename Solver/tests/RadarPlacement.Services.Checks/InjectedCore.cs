using RadarPlacement.Features;
using RadarPlacement.Core;
using RadarPlacement.Core.Configuration;
using RadarPlacement.Core.Models;
using RadarPlacement.Core.Results;

sealed class InjectedCore(RadarPlacementResult2D result) : IRadarPlacementSolver2D
{
    public int Calls { get; private set; }
    public Scene2D? Scene { get; private set; }
    public RadarSettings2D? Settings { get; private set; }
    public DiscretizationSettings2D? Discretization { get; private set; }
    public CancellationToken Token { get; private set; }
    public IProgress<SolverProgress2D>? Progress { get; private set; }
    public RadarPlacementResult2D Solve(Scene2D scene, RadarSettings2D radarSettings,
        DiscretizationSettings2D? discretization = null,
        IProgress<SolverProgress2D>? progress = null, CancellationToken cancellationToken = default)
    {
        Calls++;
        Scene = scene;
        Settings = radarSettings;
        Discretization = discretization;
        Token = cancellationToken;
        Progress = progress;
        return result;
    }
}
