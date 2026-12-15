using RadarPlacement.Core;
using RadarPlacement.Core.Results;
using RadarPlacement.Core.Spatial;
using RadarPlacement.Serialization.Internal;

namespace RadarPlacement.Serialization;

public abstract record SceneFilePlacement
{
    /// <summary>Сохраняет результат в формате исходной сцены и по запросу добавляет сетку покрытия.</summary>
    public abstract Task SaveAsync(string path, bool includeGrid = false, CancellationToken token = default);
}

public sealed record PlanarFilePlacement(SceneDocument2D Document, RadarPlacementResult2D Result) : SceneFilePlacement
{
    public override Task SaveAsync(string path, bool includeGrid = false, CancellationToken token = default) =>
        new ResultJsonWriter2D().SaveAsync(Document, Result, path, new ResultJsonOptions { IncludeCoverageGrid = includeGrid },
            cancellationToken: token);
}

public sealed record SpatialFilePlacement(SpatialSceneDocument Document, SpatialPlacementResult Result) : SceneFilePlacement
{
    public override Task SaveAsync(string path, bool includeGrid = false, CancellationToken token = default) =>
        new SpatialResultJsonWriter().SaveAsync(Document, Result, path, includeGrid, token);
}

/// <summary>Загружает один исходный JSON и направляет его в решатель по режиму сцены.</summary>
public sealed class SceneFileSolver(IRadarPlacementSolver2D planarSolver, ISpatialRadarSolver spatialSolver)
{
    /// <summary>Читает исходный JSON с проверкой размера файла и кодировки UTF-8.</summary>
    public static Task<string> ReadInputAsync(string path, CancellationToken token = default) =>
        JsonFiles.ReadAsync(path, null, token);

    /// <summary>По режиму исходной сцены выбирает JSON-контракт и соответствующий решатель.</summary>
    public SceneFilePlacement Calculate(string json, SolverRunSettings settings, IProgress<SolverProgress2D>? progress = null,
        CancellationToken token = default)
    {
        SolverSettingsJson.Validate(settings.Common);
        token.ThrowIfCancellationRequested();
        var root = StrictJsonDocument.Parse(json, null);
        string mode = JsonInput.String(root, "mode", "$");
        switch (mode)
        {
            case "2D":
                var planar = new SceneJsonReader2D().ParseDocument(root);
                return new PlanarFilePlacement(planar, planarSolver.Solve(planar.Scene, settings.Common.Radars,
                    settings.Common.Discretization, progress, token));
            case "3D":
                var spatial = new SpatialSceneJsonReader().ParseDocument(root, settings.OpenSky);
                return new SpatialFilePlacement(spatial, spatialSolver.Solve(spatial.Scene, settings.Common.Radars,
                    settings.SpatialOptions, progress, token));
            default:
                throw new RadarJsonException("$.mode", "Ожидается 2D или 3D.");
        }
    }
}
