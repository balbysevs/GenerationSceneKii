using System.Globalization;
using RadarPlacement.Core.Results;
using RadarPlacement.Serialization;
namespace RadarPlacement.Features.Repositories;

public sealed class JsonResultRepository(SceneDocumentStore documents, ResultJsonWriter2D writer) : IResultRepository
{
    public string CreateRunDirectory(string outputDirectory)
    {
        string name = "run-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N")[..8];
        string directory = Path.Combine(outputDirectory, name);
        Directory.CreateDirectory(directory);
        return directory;
    }
    public void ValidateDirectory(string path)
    {
        if (File.Exists(path)) throw new ArgumentException("Этот путь указывает на файл. Выберите папку.");
    }
    public async Task<string> SaveAsync(SceneSnapshot scene, RadarPlacementResult2D result, string sourcePath, int number,
        string directory, bool includeCoverageGrid, CancellationToken cancellationToken)
    {
        string stem = string.Concat(Path.GetFileNameWithoutExtension(sourcePath).Take(60)
            .Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '_'));
        if (stem.Length == 0) stem = "scene";
        string path = Path.Combine(directory, $"{number:D3}-{stem}.solved.json");
        await writer.SaveAsync(documents.Get(scene), result, path,
            new ResultJsonOptions { IncludeCoverageGrid = includeCoverageGrid }, cancellationToken: cancellationToken);
        return path;
    }
}
