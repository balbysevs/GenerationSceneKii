using RadarPlacement.Core;
using RadarPlacement.Core.Models;
using RadarPlacement.Core.Results;
using RadarPlacement.Serialization;

namespace RadarPlacement.Features;

/// <summary>Передаёт настройки приложения независимому вычислительному ядру.</summary>
public sealed class PlacementSolver : IPlacementSolver
{
    private readonly IRadarPlacementSolver2D _solver;
    private readonly IRadarPlacementSolver3D? _spatialSolver;

    public PlacementSolver(IRadarPlacementSolver2D solver, IRadarPlacementSolver3D? spatialSolver = null)
    {
        _solver = solver;
        _spatialSolver = spatialSolver;
    }

    /// <summary>Передаёт параметры радаров и сетки вычислительному ядру и возвращает его результат.</summary>
    public RadarPlacementResult2D Solve(Scene2D scene, SolverSettings2D settings, IProgress<SolverProgress2D>? progress, CancellationToken token) =>
        _solver.Solve(scene, settings.Radars, settings.Discretization, progress, token);

    /// <summary>Передаёт объёмную сцену и шаги высот независимому ядру 3D.</summary>
    public RadarPlacementResult3D Solve(Scene3D scene, SolverSettings2D settings, IProgress<SolverProgress2D>? progress, CancellationToken token)
    {
        if (_spatialSolver is null)
            throw new NotSupportedException("Решатель 3D не подключён.");

        if (settings.OpenSky)
            scene = scene.WithOpenSky();

        return _spatialSolver.Solve(scene, settings.Radars, settings.Discretization, settings.Spatial, progress, token);
    }
}
