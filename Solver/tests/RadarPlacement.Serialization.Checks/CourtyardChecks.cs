using System.Text.Json;
using System.Text.Json.Nodes;
using RadarPlacement.Core.Geometry;
using RadarPlacement.Core.Results;
using RadarPlacement.Serialization;
using static JsonFixtures;

internal static class CourtyardChecks
{
    internal static void CalculateAndExport()
    {
        var planarJson = SceneNode();
        AddCourtyards(planarJson);
        var spatialJson = SpatialJsonFixtures.Node();
        AddCourtyards(spatialJson);

        // A separate building fits inside the KII courtyard even though their bounds overlap.
        var planar = Read(planarJson.ToJsonString());
        var spatial = new SceneJsonReader3D().Parse(spatialJson.ToJsonString());
        Require(planar.Scene.IsObservable(new(5000, 5000)) && !planar.Scene.IsObservable(new(4750, 5000)),
            "Двор включается в наблюдаемую область, его стена исключается.");
        Require(Visibility2D.CanObserve(planar.Scene, new(6450, 5050), new(6450, 5100), 3000) &&
            !Visibility2D.CanObserve(planar.Scene, new(6450, 5050), new(6900, 5050), 3000),
            "Луч проходит по двору, но останавливается на стене.");
        var obstacle = spatial.Scene.Obstacles[0];
        Require(!Visibility3D.BlocksSegment(obstacle, new(6450, 5050, 45), new(6450, 5050, 5)) &&
            Visibility3D.BlocksSegment(obstacle, new(6450, 5050, 5), new(6900, 5050, 5)) &&
            !Visibility3D.BlocksSegment(obstacle, new(6450, 5050, 45), new(6900, 5050, 45)),
            "Вертикальный луч проходит во двор сверху, горизонтальный блокируется только под крышей.");
        Require(!Visibility3D.BlocksSegment(obstacle, new(6350, 5050, 5), new(6450, 5050, 5)) &&
            Visibility3D.BlocksSegment(obstacle, new(6350, 4950, 5), new(6350, 5100, 5)),
            "Начальное касание стены при выходе допускается, проход вдоль стены блокируется.");

        var planarResult = Solve(planar, Settings(1) with { Discretization = new() { CandidateStep = 500, CoverageStep = 100 } });
        var spatialResult = SpatialJsonFixtures.Solve(spatial);
        Require(planarResult.Coverage.GetCellState(64, 50) == CoverageCellState2D.Uncovered &&
            planarResult.Coverage.GetCellState(62, 50) == CoverageCellState2D.Excluded,
            "Карта покрытия учитывает двор и материал здания.");
        Require(planarResult.CandidatePositions.All(planar.Scene.CriticalInfrastructure.Contains) &&
            spatialResult.CandidatePositions.All(point => spatial.Scene.CriticalInfrastructure.Footprint.Contains(point.Horizontal)),
            "Все кандидаты лежат на крыше КИИ, включая внутреннюю точку вместо центра двора.");

        using var planarExport = JsonDocument.Parse(new ResultJsonWriter2D().Serialize(planar, planarResult));
        using var spatialExport = JsonDocument.Parse(new ResultJsonWriter3D().Serialize(spatial, spatialResult));
        foreach (var export in new[] { planarExport, spatialExport })
            Require(export.RootElement.GetProperty("objects")[1].GetProperty("geometry").GetProperty("footprint")
                .GetProperty("holes").GetArrayLength() == 2, "Экспорт сохраняет оба двора.");

        Geometry(planarJson, 1)["footprint"]!["holes"] = new JsonArray(Ring((6100, 4900), (6300, 4900), (6300, 5100), (6100, 5100)));
        Require(Throws<RadarJsonException>(() => Read(planarJson.ToJsonString())).JsonPath == "$.objects[1].geometry.footprint.holes",
            "Двор, пересекающий внешний контур, отклоняется.");
    }

    private static void AddCourtyards(JsonObject scene)
    {
        Geometry(scene)["footprint"]!["holes"] = new JsonArray(Ring((4750, 4750), (5250, 4750), (5250, 5250), (4750, 5250)));
        var obstacle = Geometry(scene, 1)["footprint"]!;
        obstacle["outer"] = Ring((6200, 4850), (6750, 4800), (6750, 5250), (6200, 5200));
        obstacle["holes"] = new JsonArray(Ring((6350, 4950), (6550, 4950), (6550, 5150), (6350, 5150)),
            Ring((6600, 4940), (6690, 4940), (6690, 5050), (6600, 5050)));
        Geometry(scene, 2)["footprint"]!["outer"] = Ring((4800, 4800), (4900, 4800), (4900, 4900), (4800, 4900));
    }

    private static JsonArray Ring(params (int X, int Y)[] points) =>
        new(points.Select(point => (JsonNode)new JsonObject { ["x"] = point.X, ["y"] = point.Y }).ToArray());
}
