using RadarPlacement.Core;
using RadarPlacement.Core.Configuration;
using RadarPlacement.Core.Geometry;
using RadarPlacement.Core.Models;
using RadarPlacement.Core.Results;
using RadarPlacement.Features;
using RadarPlacement.Serialization;

/// <summary>Небольшой сеанс 3D с подменяемой записью и наблюдаемым вызовом ядра.</summary>
internal sealed class SpatialServiceFixture
{
    internal ApplicationSession Session { get; } = ServiceFixtures.Session();
    internal SceneEntry Entry { get; }
    internal SpatialCore Core { get; } = new();
    internal SpatialRepository Repository { get; } = new();
    internal ResultService Results { get; }
    internal PlacementService Placement { get; }
    internal SolverSettings2D Settings { get; } = ServiceFixtures.Settings() with
    {
        Spatial = new() { VerticalCoverageStep = 2, TowerHeightStep = 30 }
    };

    /// <summary>Создаёт сцену, адаптер решателя и сервисы без консоли и JSON.</summary>
    internal SpatialServiceFixture()
    {
        var scene = new Scene3D(new Rectangle2D(0, 0, 10, 10),
            new Building3D(new Rectangle2D(4, 4, 6, 6), 0, 2), upperElevation: 10);
        Entry = new SceneEntry("spatial", new SceneSnapshot(scene, "spatial"));
        Session.AddScene(Entry);
        Results = new(Repository, Session);
        Placement = new(new PlacementSolver(new RadarPlacementSolver2D(), Core), Results);
    }

    /// <summary>Рассчитывает одну сцену с заданным токеном и сохранением результата.</summary>
    internal Task<BatchSummary> Run(CancellationToken token = default) =>
        Placement.CalculateAsync(new[] { Entry }, Settings, "virtual", new IgnoreProgress(), _ => { }, token);
}

/// <summary>Обёртка ядра, позволяющая проверить передачу настроек, отмены и сбой пересчёта.</summary>
internal sealed class SpatialCore : IRadarPlacementSolver3D
{
    internal int Calls { get; private set; }
    internal bool Fail { get; set; }
    internal SpatialSettings? Spatial { get; private set; }
    internal CancellationToken Token { get; private set; }
    internal IProgress<SolverProgress2D>? Progress { get; private set; }

    /// <summary>Запоминает параметры и запускает настоящее ядро либо имитирует ошибку.</summary>
    public RadarPlacementResult3D Solve(Scene3D scene, RadarSettings2D radars,
        DiscretizationSettings2D? grid = null, SpatialSettings? spatial = null,
        IProgress<SolverProgress2D>? progress = null, CancellationToken cancellationToken = default)
    {
        Calls++;
        Spatial = spatial;
        Token = cancellationToken;
        Progress = progress;
        if (Fail) throw new DiscretizationLimitExceededException("spatial failed");
        return new RadarPlacementSolver3D().Solve(scene, radars, grid, spatial, progress, cancellationToken);
    }
}
