using System.Runtime.CompilerServices;
using RadarPlacement.Serialization;
namespace RadarPlacement.Features.Repositories;

public sealed class SceneDocumentStore
{
    private readonly ConditionalWeakTable<SceneSnapshot, SceneDocument2D> _documents = new();
    internal SceneSnapshot Add(SceneDocument2D document)
    {
        var snapshot = new SceneSnapshot(document.Scene, document.SceneId);
        _documents.Add(snapshot, document);
        return snapshot;
    }
    internal SceneDocument2D Get(SceneSnapshot snapshot) => _documents.TryGetValue(snapshot, out var document)
        ? document : throw new ArgumentException("Исходный документ сцены отсутствует.");
}
public sealed class JsonSceneRepository(SceneDocumentStore documents, SceneJsonReader2D reader) : ISceneRepository
{
    public async Task<SceneSnapshot> LoadAsync(string path, CancellationToken cancellationToken) =>
        documents.Add(await reader.LoadAsync(path, cancellationToken: cancellationToken));
    public IReadOnlyList<string> ListFiles(string directory) => Directory.EnumerateFiles(directory, "*", SearchOption.TopDirectoryOnly)
        .Where(path => Path.GetExtension(path).Equals(".json", StringComparison.OrdinalIgnoreCase))
        .Order(StringComparer.OrdinalIgnoreCase).ToArray();
}
