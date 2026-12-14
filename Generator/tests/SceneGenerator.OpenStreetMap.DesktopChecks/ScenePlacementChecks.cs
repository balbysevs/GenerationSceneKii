using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Avalonia;
using RadarPlacement.Core.Configuration;
using RadarPlacement.Core.Results;
using RadarPlacement.Serialization;
using SceneGenerator.Desktop.Controls.Rendering;
using SceneGenerator.Desktop.Services;
using SceneGenerator.Desktop.ViewModels;

internal static class ScenePlacementChecks
{
    public static async Task RunAsync(string directory, Action<bool, string> check)
    {
        var picker = new TestFilePicker();
        var main = new MainViewModel(new Folder(directory), new Confirm(), picker)
        {
            SceneCount = 2,
            ObstacleCount = 3
        };
        var placement = main.RadarPlacement;
        check(!placement.CalculateCommand.CanExecute(null), "solver requires a scene");
        await main.GenerateCommand.ExecuteAsync(null);
        check(main.Scenes.Count == 2 && placement.CalculateCommand.CanExecute(null), "the default generation mode creates 2D scenes that can be solved");
        var selected = main.SelectedScene;
        await placement.CalculateCommand.ExecuteAsync(null);
        var solved = placement.PlanarPlacement ?? throw new Exception(placement.Error);
        check(ReferenceEquals(solved.Scene, selected) && solved.Result.Radars.Count == 1,
            "solver returns a result for the selected scene instance");
        check(solved.Source.OriginalJson.GetProperty("source").GetProperty("type").GetString() == "generated",
            "solver receives the generator's scene source metadata");
        check(solved.Result.Coverage.CoveredCellCount > 0, "computed coverage is available to the viewport");

        placement.IncludeCoverageGrid = true;
        await placement.SaveCommand.ExecuteAsync(null);
        string file = Directory.GetFiles(directory, "radars-*.json").Single();
        using var document = JsonDocument.Parse(await File.ReadAllTextAsync(file));
        var root = document.RootElement;
        check(root.GetProperty("sceneId").GetString() == selected!.Id
            && root.GetProperty("radars").GetArrayLength() == 1
            && root.GetProperty("solver").TryGetProperty("coverageGrid", out _),
            "export contains source scene, radar and optional coverage grid");

        placement.RadarCount = 1.5m;
        await placement.CalculateCommand.ExecuteAsync(null);
        check(placement.HasError && ReferenceEquals(solved, placement.Placement),
            "invalid parameters preserve the last successful result");
        main.NextSceneCommand.Execute(null);
        check(!placement.HasResult && !placement.SaveCommand.CanExecute(null), "selection never shows or exports a different scene's result");
        placement.RadarCount = 1;
        await placement.CalculateCommand.ExecuteAsync(null);
        var secondResult = placement.Placement ?? throw new Exception(placement.Error);
        main.PreviousSceneCommand.Execute(null);
        check(ReferenceEquals(solved, placement.Placement), "returning to the solved scene restores its result");
        main.SelectedScene = main.Scenes[1];
        check(ReferenceEquals(secondResult, placement.Placement), "each scene retains its own calculation");

        main.IsThreeD = true;
        await main.GenerateCommand.ExecuteAsync(null);
        check(!placement.HasResult && placement.IsSpatialScene && placement.CalculateCommand.CanExecute(null),
            "3D scene enables spatial calculation");
        check(placement.OpenSky && placement.CanToggleOpenSky, "3D starts with a manually reversible open-sky setting");
        await placement.CalculateCommand.ExecuteAsync(null);
        var defaultSpatial = placement.SpatialPlacement ?? throw new Exception(placement.Error);
        check(defaultSpatial.Result.Coverage.IsUnbounded && defaultSpatial.Result.Coverage.CoveredVolume > 0,
            "the default calculation opens a generated 3D scene above its original ceiling");
        CheckRangeDome(defaultSpatial.Result, check);

        placement.Radius = 7000;
        placement.CoverageStep = 250;
        await placement.CalculateCommand.ExecuteAsync(null);
        var wide = placement.SpatialPlacement ?? throw new Exception(placement.Error);
        var largeDome = SpatialCoverageSurface.Create(wide.Result);
        var plot = new Rect(0, 0, 400, 650);
        double antennaHeight = wide.Result.Radars.Max(radar => radar.Position.Z);
        var before = new SceneProjection3D(wide.Scene, plot, 1, default, 0, 35, 1, antennaHeight);
        var fitted = new SceneProjection3D(wide.Scene, plot, 1, default, 0, 35, 1, antennaHeight, largeDome);
        Point Project(SceneProjection3D view, Vector3 point) => view.ToScreen(
            largeDome.Origin.X + point.X, largeDome.Origin.Y + point.Y, largeDome.Origin.Z + point.Z);
        check(largeDome.Vertices.Any(point => !plot.Contains(Project(before, point))) &&
            largeDome.Vertices.All(point => plot.Contains(Project(fitted, point))),
            "fit view includes a range dome that extends beyond the scene footprint");

        placement.OpenSky = false;
        placement.Radius = 3000;
        placement.CoverageStep = 100;
        placement.RadarCount = 2;
        placement.TowerPrice = 600_000;
        await placement.CalculateCommand.ExecuteAsync(null);
        var spatial = placement.SpatialPlacement ?? throw new Exception(placement.Error);
        check(spatial.Result.Radars.Count == 2 && spatial.Result.Coverage.CoveredVolume > 0
            && spatial.Result.Coverage.ObservableVolume > 0 && !spatial.Result.Coverage.IsUnbounded,
            "turning off open sky restores the finite scene and returns two radars");
        var boundedSurface = SpatialCoverageSurface.Create(spatial.Result);
        check(boundedSurface.Triangles.Length > 0 && boundedSurface.UpperElevation <= spatial.Result.Scene.UpperElevation,
            "bounded rendering retains the calculated surface below the original ceiling");
        await placement.SaveCommand.ExecuteAsync(null);
        string spatialPath = Directory.GetFiles(directory, "radars-*.json").Single(path => path != file);
        using var exported = JsonDocument.Parse(await File.ReadAllTextAsync(spatialPath));
        var solver = exported.RootElement.GetProperty("solver");
        var radar = exported.RootElement.GetProperty("radars")[0];
        check(solver.GetProperty("settings").GetProperty("mode").GetString() == "3D"
            && radar.GetProperty("position").GetProperty("z").GetDouble() > 0
            && radar.GetProperty("towerCost").GetDecimal() == spatial.Result.Radars[0].TowerCost
            && solver.GetProperty("settings").GetProperty("spatial").GetProperty("towerCostAt30Meters").GetDecimal() == 600_000
            && solver.GetProperty("coverageGrid").GetProperty("coveredMask").GetBytesFromBase64().Any(value => value != 0),
            "3D JSON includes Z, tower cost and optional volume grid");

        check(placement.RadarOptions.SequenceEqual(new[] { "Все радары", "Радар 1", "Радар 2" }),
            "the selector contains union and both radars");
        var cells = spatial.Result.Coverage;
        check(cells.CoveredIndices(0).Union(cells.CoveredIndices(1)).Order().SequenceEqual(cells.CoveredIndices()),
            "the union of per-radar coverage is the combined 3D coverage");
        check(new SpatialSettings { TowerCostAt30Meters = 600_000 }.Cost(15) == 300_000,
            "tower price is proportional to height");
        placement.SelectedRadarIndex = 2;
        check(placement.RadarDetails.Contains("Радар 2") && !placement.RadarDetails.Contains("Радар 1"),
            "coordinates match the selected radar");

        picker.SavePath = Path.Combine(directory, "solver-settings.json");
        await placement.SaveSolverSettingsCommand.ExecuteAsync(null);
        placement.TowerPrice = 123;
        picker.OpenPath = picker.SavePath;
        await placement.LoadSolverSettingsCommand.ExecuteAsync(null);
        check(!placement.HasError && placement.TowerPrice == 600_000 && placement.RadarCount == 2,
            "solver settings round-trip independently of generator settings");

        string legacySettings = Path.Combine(directory, "legacy-settings.json");
        await File.WriteAllTextAsync(legacySettings, """
            {"schemaVersion":"1.0","mode":"3D","radarCount":2,"radius":3000,
             "verticalStep":250,"towerStep":5,"towerPrice":500000,"openSky":true}
            """);
        picker.OpenPath = legacySettings;
        await placement.LoadSolverSettingsCommand.ExecuteAsync(null);
        check(!placement.HasError && placement.OpenSky && placement.VerticalStep == 250 && placement.TowerPrice == 500_000,
            "the integrated settings reader supports previously saved 3D settings");
        placement.CoverageStep = 250;
        await placement.CalculateCommand.ExecuteAsync(null);
        var overrideResult = placement.SpatialPlacement ?? throw new Exception(placement.Error);
        check(!placement.HasError && overrideResult.Source.Scene.UpperElevation is not null &&
            overrideResult.Result.Coverage.IsUnbounded, "the open-sky switch overrides a finite scene");
        CheckRangeDome(overrideResult.Result, check);
        var overrideJson = new ResultJsonWriter3D().Serialize(overrideResult.Source, overrideResult.Result);
        using var overrideDocument = JsonDocument.Parse(overrideJson);
        check(overrideDocument.RootElement.GetProperty("solver").GetProperty("settings").GetProperty("openSky").GetBoolean(),
            "the exported settings explain the override without altering the input bounds");

        var source = JsonNode.Parse(spatial.Source.OriginalJson.GetRawText())!;
        ((JsonObject)source["bounds"]!["max"]!).Remove("z");
        check(new SceneJsonReader3D().Parse(source.ToJsonString()).Scene.UpperElevation is null,
            "the 3D reader accepts an omitted upper bound");

        string openScene = Path.Combine(directory, "open-sky.json");
        string planarScene = Path.Combine(directory, "planar.json");
        string invalidScene = Path.Combine(directory, "invalid.json");
        await File.WriteAllTextAsync(openScene, source.ToJsonString());
        await File.WriteAllTextAsync(planarScene, "\uFEFF" + solved.Source.OriginalJson.GetRawText());
        await File.WriteAllTextAsync(invalidScene, "{");
        picker.ScenePaths = [openScene, invalidScene, planarScene];
        int beforeOpen = main.Scenes.Count;
        await main.OpenSceneFilesCommand.ExecuteAsync(null);
        check(main.Scenes.Count == beforeOpen + 2 && main.ErrorMessage.Contains("invalid.json")
            && placement.IsSpatialScene && placement.OpenSky && !placement.CanToggleOpenSky,
            "opening multiple scenes keeps existing scenes, reports bad JSON and recognizes an unbounded 3D scene");
        placement.VerticalStep = 200;
        placement.CoverageStep = 250;
        await placement.CalculateCommand.ExecuteAsync(null);
        check(placement.SpatialPlacement is { Result: { Coverage: { CoveredVolume: > 0, CoveragePercent: null } } },
            "open-sky calculation returns a finite volume without inventing a percentage");
        check(placement.SpatialPlacement is { } reopened
            && !reopened.Source.OriginalJson.GetProperty("bounds").GetProperty("max").TryGetProperty("z", out _),
            "solver receives the original input instead of the temporary bounds used for display");

        main.SelectedScene = main.Scenes[^1];
        await placement.CalculateCommand.ExecuteAsync(null);
        check(placement.PlanarPlacement is { Result: { Radars.Count: 2 } },
            "a 2D JSON opened in the same list can be solved");

        placement.OpenSky = false;
        await placement.CalculateBatchCommand.ExecuteAsync(null);
        check(!placement.HasError && placement.HasBatchResults && placement.SaveBatchCommand.CanExecute(null),
            "a mixed scene list can be calculated in one run");
        await placement.SaveBatchCommand.ExecuteAsync(null);
        var files = Directory.GetFiles(directory, "*.solved.json", SearchOption.AllDirectories);
        check(files.Length == main.Scenes.Count, "the series export writes one result file per scene");
        var modes = new HashSet<string>();
        foreach (string resultPath in files)
        {
            using var batchDocument = JsonDocument.Parse(await File.ReadAllTextAsync(resultPath));
            var result = batchDocument.RootElement;
            modes.Add(result.GetProperty("mode").GetString()!);
            check(result.GetProperty("radars").GetArrayLength() == 2, "series export uses the chosen radar count");
        }
        check(modes.SetEquals(["2D", "3D"]), "the same export contains both modes");

        // Only the third scene has an unbounded grid. Force its grid over the cell limit.
        main.SelectedScene = main.Scenes[2];
        placement.VerticalStep = 0.01m;
        await placement.CalculateBatchCommand.ExecuteAsync(null);
        check(placement.HasError && placement.HasBatchResults && !placement.HasResult,
            "a failed recalculation does not expose a previous result for the selected scene");
        var firstFolder = Path.GetDirectoryName(files[0]);
        await placement.SaveBatchCommand.ExecuteAsync(null);
        var retryFiles = Directory.GetFiles(directory, "*.solved.json", SearchOption.AllDirectories)
            .Where(path => Path.GetDirectoryName(path) != firstFolder).Select(Path.GetFileName).ToHashSet();
        check(retryFiles.SetEquals(["scene-0001.solved.json", "scene-0002.solved.json", "scene-0004.solved.json"]),
            "partial export skips failed scenes and keeps the original scene numbers");
        main.SelectedScene = main.Scenes[0];
        placement.RadarCount = 1.5m;
        await placement.CalculateBatchCommand.ExecuteAsync(null);
        check(placement.HasError && placement.HasResult && placement.HasBatchResults,
            "invalid settings do not discard results before a new series starts");
    }

    private static void CheckRangeDome(RadarPlacementResult3D result, Action<bool, string> check)
    {
        int index = result.Radars.Count - 1;
        var radar = result.Radars[index];
        var dome = SpatialCoverageSurface.Create(result, index);
        var center = new Vector3((float)(radar.Position.X - dome.Origin.X), (float)(radar.Position.Y - dome.Origin.Y), 0);
        check(dome.Origin.Z == result.Scene.GroundElevation && dome.Vertices.Length > 100 && dome.Triangles.Length > 100 &&
            dome.Vertices.Min(p => p.Z) == 0 && Math.Abs(dome.Vertices.Max(p => p.Z) - radar.Radius) < .01 &&
            dome.Vertices.All(p => p.Z >= 0 && Math.Abs(Vector3.Distance(p, center) - radar.Radius) < .01),
            "the selected radar renders a true hemisphere centred at ground level");
        check(dome.Normals.All(normal => Math.Abs(normal.LengthSquared() - 1) < .001) &&
            SpatialCoverageSurface.Create(result).Vertices.Length == result.Radars.Count * dome.Vertices.Length,
            "open-sky domes have smooth radial normals and follow radar selection");
    }

    private sealed class TestFilePicker : ISettingsFilePicker, ISceneFilesPicker
    {
        public string? OpenPath { get; set; }
        public string? SavePath { get; set; }
        public IReadOnlyList<string> ScenePaths { get; set; } = [];
        public Task<string?> PickOpenFileAsync() => Task.FromResult(OpenPath);
        public Task<string?> PickSaveFileAsync() => Task.FromResult(SavePath);
        public Task<IReadOnlyList<string>> PickSceneFilesAsync() => Task.FromResult(ScenePaths);
    }
}
