using RadarPlacement.Core;
using RadarPlacement.Core.Models;
using RadarPlacement.Core.Results;
using RadarPlacement.Serialization;

namespace RadarPlacement.Features;

/// <summary>Расчёт одной сцены с параметрами приложения.</summary>
public interface IPlacementSolver
{
    /// <summary>Ищет оптимальную расстановку для одной сцены с заданными настройками, прогрессом и отменой.</summary>
    RadarPlacementResult2D Solve(Scene2D scene, SolverSettings2D settings, IProgress<SolverProgress2D>? progress, CancellationToken token);

    /// <summary>Вычисляет расстановку в объёме. Реализации для одного 2D сообщают о неподдерживаемом режиме.</summary>
    RadarPlacementResult3D Solve(Scene3D scene, SolverSettings2D settings, IProgress<SolverProgress2D>? progress, CancellationToken token) =>
        throw new NotSupportedException("Решатель 3D не подключён.");
}
