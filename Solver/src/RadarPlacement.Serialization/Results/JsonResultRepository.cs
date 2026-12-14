using System.Globalization;
using RadarPlacement.Core.Results;
using RadarPlacement.Serialization;
namespace RadarPlacement.Features.Repositories;

/// <summary>Создаёт каталоги запусков и сохраняет рассчитанные сцены в JSON-файлы.</summary>
public sealed class JsonResultRepository : IResultRepository
{
    private readonly SceneDocumentStore _documents;
    private readonly ResultJsonWriter2D _writer;
    private readonly ResultJsonWriter3D _spatialWriter;

    public JsonResultRepository(SceneDocumentStore documents, ResultJsonWriter2D writer, ResultJsonWriter3D? spatialWriter = null)
    {
        _documents = documents;
        _writer = writer;
        _spatialWriter = spatialWriter ?? new ResultJsonWriter3D();
    }

    /// <summary>Создаёт каталог отдельного запуска с датой, временем и случайным суффиксом.</summary>
    public string CreateRunDirectory(string outputDirectory)
    {
        string name = "run-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N")[..8];
        string directory = Path.Combine(outputDirectory, name);
        Directory.CreateDirectory(directory);
        return directory;
    }

    /// <summary>Проверяет, не занят ли путь каталога результатов существующим файлом.</summary>
    public void ValidateDirectory(string path)
    {
        if (File.Exists(path)) throw new ArgumentException("Этот путь указывает на файл. Выберите папку.");
    }

    /// <summary>Записывает расчёт вместе с исходным документом сцены и возвращает путь к файлу результата.</summary>
    public async Task<string> SaveAsync(SceneSnapshot scene, RadarPlacementResult2D result, string sourcePath, int number,
        string directory, bool includeCoverageGrid, CancellationToken cancellationToken)
    {
        string path = ResultPath(sourcePath, number, directory);
        await _writer.SaveAsync(_documents.Get(scene), result, path,
            new ResultJsonOptions { IncludeCoverageGrid = includeCoverageGrid }, cancellationToken: cancellationToken);
        return path;
    }

    /// <summary>Записывает пространственный расчёт вместе с исходными полями документа.</summary>
    public async Task<string> SaveAsync(SceneSnapshot scene, RadarPlacementResult3D result, string sourcePath, int number,
        string directory, bool includeCoverageGrid, CancellationToken cancellationToken)
    {
        string path = ResultPath(sourcePath, number, directory);
        await _spatialWriter.SaveAsync(_documents.GetSpatial(scene), result, path,
            new ResultJsonOptions { IncludeCoverageGrid = includeCoverageGrid }, cancellationToken: cancellationToken);
        return path;
    }

    /// <summary>Формирует безопасное имя с номером записи, различая одноимённые исходные файлы.</summary>
    private static string ResultPath(string sourcePath, int number, string directory)
    {
        string stem = string.Concat(Path.GetFileNameWithoutExtension(sourcePath).Take(60)
            .Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '_'));
        if (stem.Length == 0) stem = "scene";
        return Path.Combine(directory, $"{number:D3}-{stem}.solved.json");
    }
}
