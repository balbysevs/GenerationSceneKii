using RadarPlacement.Core.Configuration;
using RadarPlacement.Core.Models;
using RadarPlacement.Core.Results;

namespace RadarPlacement.Core;

/// <summary>Независимый контракт вычислений 3D для консоли, UI и тестов.</summary>
public interface IRadarPlacementSolver3D
{
    /// <summary>Вычисляет точный максимум объёмного покрытия с подбором высот вышек.</summary>
    RadarPlacementResult3D Solve(Scene3D scene, RadarSettings2D radars,
        DiscretizationSettings2D? grid = null, SpatialSettings? spatial = null,
        IProgress<SolverProgress2D>? progress = null, CancellationToken cancellationToken = default);
}
