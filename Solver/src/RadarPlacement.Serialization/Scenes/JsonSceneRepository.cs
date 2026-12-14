using RadarPlacement.Serialization;
using RadarPlacement.Serialization.Internal;

namespace RadarPlacement.Features.Repositories;

/// <summary>Находит файлы сцен, читает JSON и регистрирует исходные документы.</summary>
public sealed class JsonSceneRepository : ISceneRepository
{
    private readonly SceneDocumentStore _documents;
    private readonly SceneJsonReader2D _reader;
    private readonly SceneJsonReader3D _spatialReader;

    public JsonSceneRepository(SceneDocumentStore documents, SceneJsonReader2D reader, SceneJsonReader3D? spatialReader = null)
    {
        _documents = documents;
        _reader = reader;
        _spatialReader = spatialReader ?? new SceneJsonReader3D();
    }

    /// <summary>Читает JSON с диска и регистрирует снимок вместе с исходным документом.</summary>
    public async Task<SceneSnapshot> LoadAsync(string path, CancellationToken cancellationToken)
    {
        string json = await JsonFiles.ReadAsync(path, null, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        var root = StrictJsonDocument.Parse(json, null);
        string mode = JsonInput.String(root, "mode", "$");
        SceneSnapshot snapshot;
        if (mode == "3D")
            snapshot = _documents.Add(_spatialReader.ParseDocument(root));
        else
            snapshot = _documents.Add(_reader.ParseDocument(root));
        cancellationToken.ThrowIfCancellationRequested();
        return snapshot;
    }

    /// <summary>Возвращает отсортированные пути к JSON-файлам непосредственно в указанном каталоге.</summary>
    public IReadOnlyList<string> ListFiles(string directory) => Directory.EnumerateFiles(directory, "*", SearchOption.TopDirectoryOnly)
        .Where(path => Path.GetExtension(path).Equals(".json", StringComparison.OrdinalIgnoreCase))
        .Order(StringComparer.OrdinalIgnoreCase).ToArray();
}
