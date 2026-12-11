using System;
using System.Threading;
using System.Threading.Tasks;
using RadarPlacement.Core;
using RadarPlacement.Core.Results;
using RadarPlacement.Core.Spatial;
using RadarPlacement.Serialization;
using SceneGenerator.Core.Models;
using SceneGenerator.Serialization.Dto;

namespace SceneGenerator.Desktop.Services;

public abstract record ScenePlacement(Scene Scene);
public sealed record ScenePlacement2D(Scene Scene, SceneDocument2D Source, RadarPlacementResult2D Result) : ScenePlacement(Scene);
public sealed record ScenePlacement3D(Scene Scene, SpatialSceneDocument Source, SpatialPlacementResult Result) : ScenePlacement(Scene);

public interface IScenePlacementService
{
    /// <summary>Рассчитывает выбранную сцену. Если передан исходный JSON, решатель использует его вместе с исходными метаданными.</summary>
    Task<ScenePlacement> CalculateAsync(Scene scene, SceneSourceDto source, SolverRunSettings settings,
        IProgress<SolverProgress2D> progress, CancellationToken cancellationToken, string? originalJson = null);

    /// <summary>Сохраняет исходную сцену и результат расчёта. Сетку покрытия добавляет по запросу.</summary>
    Task SaveAsync(ScenePlacement placement, string path, bool includeCoverage);
}
