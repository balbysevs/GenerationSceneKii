using RadarPlacement.Core;
using RadarPlacement.Core.Results;
using RadarPlacement.Features;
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

public sealed record SpatialFilePlacement(SceneDocument3D Document, RadarPlacementResult3D Result) : SceneFilePlacement
{
    public override Task SaveAsync(string path, bool includeGrid = false, CancellationToken token = default) =>
        new ResultJsonWriter3D().SaveAsync(Document, Result, path,
            new ResultJsonOptions { IncludeCoverageGrid = includeGrid }, cancellationToken: token);
}

/// <summary>Загружает один исходный JSON и направляет его в решатель по режиму сцены.</summary>
public sealed class SceneFileSolver
{
    private readonly IPlacementSolver _solver;

    public SceneFileSolver(IPlacementSolver solver)
    {
        _solver = solver;
    }

    /// <summary>Читает исходный JSON с проверкой размера файла и кодировки UTF-8.</summary>
    public static Task<string> ReadInputAsync(string path, CancellationToken token = default) =>
        JsonFiles.ReadAsync(path, null, token);

    /// <summary>По режиму исходной сцены выбирает JSON-контракт и соответствующий решатель.</summary>
    public SceneFilePlacement Calculate(string json, SolverSettings2D settings, IProgress<SolverProgress2D>? progress = null,
        CancellationToken token = default)
    {
        SolverSettingsJson.Validate(settings);
        token.ThrowIfCancellationRequested();
        var root = StrictJsonDocument.Parse(json, null);
        string mode = JsonInput.String(root, "mode", "$");
        switch (mode)
        {
            case "2D":
                var planar = new SceneJsonReader2D().ParseDocument(root);
                return new PlanarFilePlacement(planar, _solver.Solve(planar.Scene, settings, progress, token));
            case "3D":
                var spatial = new SceneJsonReader3D().ParseDocument(root);
                return new SpatialFilePlacement(spatial, _solver.Solve(spatial.Scene, settings, progress, token));
            default:
                throw new RadarJsonException("$.mode", "Ожидается 2D или 3D.");
        }
    }
}
