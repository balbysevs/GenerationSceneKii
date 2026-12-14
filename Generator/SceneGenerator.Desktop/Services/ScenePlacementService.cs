using System;
using System.Threading;
using System.Threading.Tasks;
using RadarPlacement.Core;
using RadarPlacement.Features;
using RadarPlacement.Serialization;
using SceneGenerator.Core.Models;
using SceneGenerator.Serialization;
using SceneGenerator.Serialization.Dto;

namespace SceneGenerator.Desktop.Services;

public sealed class ScenePlacementService(IRadarPlacementSolver2D planarSolver, IRadarPlacementSolver3D spatialSolver) : IScenePlacementService
{
    private readonly SceneFileSolver _solver = new(new PlacementSolver(planarSolver, spatialSolver));

    /// <inheritdoc />
    public Task<ScenePlacement> CalculateAsync(Scene scene, SceneSourceDto source, SolverSettings2D settings,
        IProgress<SolverProgress2D> progress, CancellationToken cancellationToken, string? originalJson = null) =>
        Task.Run<ScenePlacement>(() =>
        {
            string json = originalJson ?? new JsonSceneExporter(source).Serialize(scene);
            return _solver.Calculate(json, settings, progress, cancellationToken) switch
            {
                PlanarFilePlacement planar => new ScenePlacement2D(scene, planar.Document, planar.Result),
                SpatialFilePlacement spatial => new ScenePlacement3D(scene, spatial.Document, spatial.Result),
                _ => throw new InvalidOperationException("Неподдерживаемый тип результата.")
            };
        }, cancellationToken);

    /// <inheritdoc />
    public Task SaveAsync(ScenePlacement placement, string path, bool includeCoverage) => Task.Run(() => placement switch
    {
        ScenePlacement2D planar => new PlanarFilePlacement(planar.Source, planar.Result).SaveAsync(path, includeCoverage),
        ScenePlacement3D spatial => new SpatialFilePlacement(spatial.Source, spatial.Result).SaveAsync(path, includeCoverage),
        _ => throw new ArgumentException("Неподдерживаемый тип результата.", nameof(placement))
    });
}
