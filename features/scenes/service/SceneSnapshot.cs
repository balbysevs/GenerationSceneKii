using RadarPlacement.Core.Models;
namespace RadarPlacement.Features;
// The repository associates this immutable snapshot with its original source document.
public sealed class SceneSnapshot(Scene2D scene, string sceneId)
{
    public Scene2D Scene { get; } = scene;
    public string SceneId { get; } = sceneId;
}
public interface ISceneRepository
{
    Task<SceneSnapshot> LoadAsync(string path, CancellationToken cancellationToken);
    IReadOnlyList<string> ListFiles(string directory);
}
