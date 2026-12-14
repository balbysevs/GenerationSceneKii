using System.Text.Json.Nodes;
using RadarPlacement.Core;
using RadarPlacement.Core.Results;
using RadarPlacement.Serialization;

internal static class SpatialJsonFixtures
{
    /// <summary>Переиспользует форму реального экспорта генератора, задавая пространственные высоты.</summary>
    internal static JsonObject Node()
    {
        var node = JsonFixtures.SceneNode();
        node["mode"] = "3D";
        node["bounds"]!["max"]!["z"] = 50;
        for (int i = 0; i < node["objects"]!.AsArray().Count; i++)
            node["objects"]![i]!["geometry"]!["height"] = i == 0 ? 20 : 40;
        return node;
    }

    /// <summary>Создаёт параметры быстрой пространственной проверки.</summary>
    internal static SolverSettings2D Settings() => new()
    {
        Radars = new() { Radius = 3000, RadarCount = 2 },
        Discretization = new() { CandidateStep = 2000, CoverageStep = 2500 },
        Spatial = new() { VerticalCoverageStep = 10, TowerHeightStep = 15 }
    };

    /// <summary>Запускает 3D-ядро на документе с фиксированными параметрами.</summary>
    internal static RadarPlacementResult3D Solve(SceneDocument3D document)
    {
        var settings = Settings();
        return new RadarPlacementSolver3D().Solve(document.Scene, settings.Radars, settings.Discretization, settings.Spatial);
    }
}
