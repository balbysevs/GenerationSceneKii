using System.Text.Json;
using RadarPlacement.Core;
using RadarPlacement.Serialization;
using static JsonFixtures;

internal static class SpatialFileChecks
{
    /// <summary>Проверяет бесконечную область, запись с отменой, UTF-8 и отсутствие частичных результатов.</summary>
    internal static void Files()
    {
        var node = SpatialJsonFixtures.Node();
        node["bounds"]!["max"]!.AsObject().Remove("z");
        using var directory = new TestDirectory();
        string sourcePath = Path.Combine(directory.Path, "объём.json");
        File.WriteAllText(sourcePath, node.ToJsonString(), new System.Text.UTF8Encoding(true));
        var source = new SceneJsonReader3D().LoadAsync(sourcePath).GetAwaiter().GetResult();
        var settings = SpatialJsonFixtures.Settings();
        var result = new RadarPlacementSolver3D().Solve(source.Scene, settings.Radars, settings.Discretization,
            settings.Spatial! with { VerticalCoverageStep = 1000 });
        var writer = new ResultJsonWriter3D();
        string output = Path.Combine(directory.Path, "результат.json");
        writer.Save(source, result, output);
        string before = File.ReadAllText(output);
        using var parsed = JsonDocument.Parse(before);
        var coverage = parsed.RootElement.GetProperty("solver").GetProperty("coverage");
        Require(coverage.GetProperty("observableVolume").ValueKind == JsonValueKind.Null &&
            coverage.GetProperty("coveragePercent").ValueKind == JsonValueKind.Null, "Бесконечность сериализована неверно.");
        Throws<IOException>(() => writer.Save(source, result, output));
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        Throws<OperationCanceledException>(() => writer.SaveAsync(source, result, output, overwrite: true,
            cancellationToken: cancel.Token).GetAwaiter().GetResult());
        Require(File.ReadAllText(output) == before && Directory.GetFiles(directory.Path, "*.tmp").Length == 0, "Отмена изменила файл.");
        Throws<OperationCanceledException>(() => new SceneJsonReader3D().LoadAsync(sourcePath,
            cancellationToken: cancel.Token).GetAwaiter().GetResult());
    }
}
