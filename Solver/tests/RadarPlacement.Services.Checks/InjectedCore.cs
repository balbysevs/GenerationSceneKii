using RadarPlacement.Features;
using RadarPlacement.Core;
using RadarPlacement.Core.Configuration;
using RadarPlacement.Core.Models;
using RadarPlacement.Core.Results;

/// <summary>Тестовая реализация ядра, сохраняющая переданные аргументы и возвращающая заданный результат.</summary>
sealed class InjectedCore : IRadarPlacementSolver2D
{
    private readonly RadarPlacementResult2D _result;

    public InjectedCore(RadarPlacementResult2D result)
    {
        _result = result;
    }

    public int Calls { get; private set; }
    public Scene2D? Scene { get; private set; }
    public RadarSettings2D? Settings { get; private set; }
    public DiscretizationSettings2D? Discretization { get; private set; }
    public CancellationToken Token { get; private set; }
    public IProgress<SolverProgress2D>? Progress { get; private set; }

    /// <summary>Запоминает параметры вызова ядра и возвращает заранее подготовленный результат.</summary>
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
        return _result;
    }
}
