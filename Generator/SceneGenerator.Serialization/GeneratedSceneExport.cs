using SceneGenerator.Core.Generation;
using SceneGenerator.Core.Models;
using SceneGenerator.Serialization.Dto;

namespace SceneGenerator.Serialization;

public static class GeneratedSceneExport
{
    /// <summary>Сохраняет каждую сгенерированную сцену и возвращает путь после успешной записи.</summary>
    public static IEnumerable<(Scene Scene, string Path)> Write(GeneratedSceneSource source,
        string directory, CancellationToken cancellationToken = default)
    {
        int index = 0;
        cancellationToken.ThrowIfCancellationRequested();
        foreach (Scene scene in source.GetScenes())
        {
            cancellationToken.ThrowIfCancellationRequested();
            index++;
            var exporter = new JsonSceneExporter(new SceneSourceDto
            {
                Type = "generated",
                Seed = source.Seed,
                SequenceIndex = index
            });
            string path = Path.Combine(directory, $"scene-{index:D6}.json");
            exporter.Export(scene, path);
            yield return (scene, path);
        }
    }
}
