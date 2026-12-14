using RadarPlacement.Core.Results;
using RadarPlacement.Features;

/// <summary>Хранилище в памяти, различающее вызовы записи 2D и 3D.</summary>
internal sealed class SpatialRepository : IResultRepository
{
    internal bool Fail { get; set; }
    internal bool IncludeGrid { get; private set; }
    internal RadarPlacementResult3D? Written { get; private set; }
    internal int PlanarWrites { get; private set; }

    /// <summary>Возвращает условную папку, не обращаясь к диску.</summary>
    public string CreateRunDirectory(string outputDirectory) => "virtual";
    /// <summary>Принимает любой путь для хранилища в памяти.</summary>
    public void ValidateDirectory(string path) { }

    /// <summary>Учитывает запись плоского результата смешанной серии.</summary>
    public Task<string> SaveAsync(SceneSnapshot scene, RadarPlacementResult2D result, string sourcePath,
        int number, string directory, bool includeCoverageGrid, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        PlanarWrites++;
        return Task.FromResult(directory + "/planar");
    }

    /// <summary>Запоминает объёмный результат и параметры экспорта либо имитирует сбой записи.</summary>
    public Task<string> SaveAsync(SceneSnapshot scene, RadarPlacementResult3D result, string sourcePath,
        int number, string directory, bool includeCoverageGrid, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (Fail) throw new IOException("write failed");
        ServiceFixtures.Require(ReferenceEquals(scene.SpatialScene, result.Scene), "Передана чужая сцена.");
        Written = result;
        IncludeGrid = includeCoverageGrid;
        return Task.FromResult(directory + "/spatial");
    }
}
