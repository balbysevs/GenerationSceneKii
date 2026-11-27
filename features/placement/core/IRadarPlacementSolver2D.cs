using RadarPlacement.Core.Configuration;
using RadarPlacement.Core.Models;
using RadarPlacement.Core.Results;

namespace RadarPlacement.Core;

/// <summary>Контракт вычислительного ядра для подключения через DI.</summary>
public interface IRadarPlacementSolver2D
{
    /// <summary>Находит оптимальное размещение с поддержкой прогресса и отмены.</summary>
    RadarPlacementResult2D Solve(Scene2D scene, RadarSettings2D radarSettings,
        DiscretizationSettings2D? discretization = null, IProgress<SolverProgress2D>? progress = null,
        CancellationToken cancellationToken = default);
}
