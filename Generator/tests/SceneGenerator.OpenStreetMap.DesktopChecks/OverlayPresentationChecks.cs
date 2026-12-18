using Vector3 = System.Numerics.Vector3;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using RadarPlacement.Core;
using RadarPlacement.Core.Geometry;
using RadarPlacement.Core.Models;
using SceneGenerator.Core.Models;
using Box3D = SceneGenerator.Core.Geometry.Box3D;
using SceneGenerator.Desktop.Controls;
using SceneGenerator.Desktop.Controls.Rendering;
using SceneGenerator.Desktop.Views;

internal static class OverlayPresentationChecks
{
    internal static async Task RunAsync(MainWindow window, Action<bool, string> check, string artifacts)
    {
        if (!window.IsVisible) window.Show();
        var viewport = window.FindControl<SceneView>("SceneViewport")!;
        var toggle = window.FindControl<CheckBox>("RadioShadowToggle")!;
        var panel = toggle.GetVisualAncestors().OfType<StackPanel>().First();
        check(!panel.IsEffectivelyVisible, "with no active result, the overlay controls stay hidden");
        panel.SetCurrentValue(Visual.IsVisibleProperty, true);
        check(toggle.IsEffectivelyVisible, "the stub exposes the overlay controls");

        viewport.SetCurrentValue(SceneView.ShowRadioShadowsProperty, true);
        viewport.SetCurrentValue(SceneView.RadioShadowSourceCountProperty, 1);
        await Task.Delay(50);
        check(toggle.IsEnabled && toggle.IsChecked == true && viewport.RadioShadowLabel == "Радиотени 3D",
            "one radar keeps the single-source display");

        viewport.SetCurrentValue(SceneView.RadioShadowSourceCountProperty, 2);
        await Task.Delay(50);
        Capture(window, Path.Combine(artifacts, "overlay-overview-controls.png"));
        check(toggle.IsEnabled && toggle.IsChecked == true && viewport.RadioShadowLabel == "Общие слепые зоны 3D",
            "the overview enables the common blind-zone layer");
        check(toggle.GetVisualDescendants().OfType<TextBlock>().Any(label => label.Text == viewport.RadioShadowLabel),
            "the checkbox displays the common blind-zone label");

        viewport.SetCurrentValue(SceneView.SelectedRadarIndexProperty, 1);
        await Task.Delay(50);
        check(toggle.IsEnabled && toggle.IsChecked == true && viewport.RadioShadowLabel == "Общие слепые зоны 3D",
            "selecting one radar does not change the shadow layer");
        toggle.SetCurrentValue(CheckBox.IsCheckedProperty, false);
        await Task.Delay(50);
        check(!viewport.ShowRadioShadows, "the checkbox can hide the common volume");

        CheckBlindZones(check);
        CheckRisingShadow(check);
    }

    internal static void CheckRisingShadow(Action<bool, string> check)
    {
        const double wallX = 20, roofHeight = 45;
        var scene = new Scene3D(new(0, 0, 80, 60), new Building3D(new(2, 27, 4, 33), 0, 2),
            [new Building3D(new(wallX, 10, 24, 50), 0, roofHeight)], upperElevation: 120);
        var result = new RadarPlacementSolver3D().Solve(scene, new() { RadarCount = 1, Radius = 110 },
            new() { CoverageStep = 4 }, new() { VerticalCoverageStep = 4 });
        var radar = result.Radars.Single();
        var zones = new SpatialBlindZones(result);
        var y = radar.Position.Y;
        double Boundary(double x) => radar.Position.Z + (roofHeight - radar.Position.Z) *
            (x - radar.Position.X) / (wallX - radar.Position.X);
        var z = (Boundary(28) + Boundary(42)) / 2;
        var near = new Point3D(28, y, z);
        var far = new Point3D(42, y, z);
        var clearAbove = new Point3D(42, y, Boundary(42) + 4);
        check(radar.Position.Z < roofHeight && z > roofHeight, "radar below roof; horizontal slice above it");
        check(Visibility3D.CanObserve(scene, radar.Position, near, radar.Radius)
            && !Visibility3D.CanObserve(scene, radar.Position, far, radar.Radius)
            && Visibility3D.CanObserve(scene, radar.Position, clearAbove, radar.Radius),
            "solver visibility follows the rising roof tangent, not a fixed down slope");
        check(!zones.IsBlind(near) && zones.IsBlind(far) && !zones.IsBlind(clearAbove),
            "a single observer shades only the hidden part of the above-roof slice");
        var mesh = zones.Surface ?? throw new Exception("Single radar should produce a shadow surface.");
        Vector3 Local(Point3D p) => new((float)(p.X - mesh.Origin.X), (float)(p.Y - mesh.Origin.Y),
            (float)(p.Z - mesh.Origin.Z));
        check(mesh.UpperElevation > roofHeight && InsideSurface(mesh, Local(far))
            && !InsideSurface(mesh, Local(near)) && !InsideSurface(mesh, Local(clearAbove)),
            "3D mesh rises above the roof but does not fill visible air");
        check(!zones.IsBlind(new(22, y, 20)) && !zones.IsBlind(new(79, 59, 120)),
            "the building interior and points beyond the radar radius are not shadows");
        var renderScene = new Scene("rising-shadow", SceneMode.ThreeD, new Box3D(new(0, 0, 0), new(80, 60, 120)),
            new SceneObject("roof", SceneObjectType.Kii, new Box3D(new(2, 27, 0), new(2, 6, 2))));
            renderScene.AddObstacle(new SceneObject("wall", SceneObjectType.Obstacle, new Box3D(new(wallX, 10, 0), new(4, 40, roofHeight))));
        var viewport = new SceneView { Scene = renderScene, ShowRadioShadows = true, ShowCoverageVolume = false,
            ShowShadowSlice = true, SpatialPlacement = new(renderScene, null!, result) };
        viewport.SetCurrentValue(SceneView.ShadowHeightProperty, z);
        var camera = new SceneProjection3D(renderScene, new Rect(0, 0, 400, 300), 1, default, 0, 76, 1);
        const System.Reflection.BindingFlags Private = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        typeof(SceneView).GetMethod("UpdateRenderer3D", Private)!.Invoke(viewport, [camera, false]);
        var renderer = (Scene3DRenderer)typeof(SceneView).GetField("_renderer3D", Private)!.GetValue(viewport)!;
        check(viewport.ShadowHeightLimit >= z && viewport.HasVolumetricShadows &&
            (double)typeof(Scene3DRenderer).GetField("_sliceElevation", Private)!.GetValue(renderer)! == z,
            "viewport sends a single radar's real above-roof slice and volume to the renderer");
        renderer.Dispose();
    }
    // Diagnostic: an analytic ray through a narrow obstacle can be missed by the sampled volume.
    internal static void InspectThinShadow(Action<bool, string> check)
    {
        var scene = new Scene3D(new(0, 0, 120, 120), new Building3D(new(8, 11, 10, 11.4), 0, 2),
            [new Building3D(new(28, 11, 30, 11.4), 0, 42)], upperElevation: 100);
        var result = new RadarPlacementSolver3D().Solve(scene, new() { RadarCount = 1, Radius = 120 },
            new() { CoverageStep = 30 }, new() { VerticalCoverageStep = 20 });
        var radar = result.Radars.Single().Position;
        var blocked = new Point3D(86, radar.Y, 27);
        var clear = new Point3D(86, radar.Y + 10, 27);
        var zones = new SpatialBlindZones(result);
        var mesh = zones.Surface;
        check(zones.IsBlind(blocked) && !zones.IsBlind(clear),
            "thin obstacle blocks the analytic line of sight but not the offset control ray");
        bool meshIncludesWitness = mesh is not null && InsideSurface(mesh,
            new Vector3((float)(blocked.X - mesh.Origin.X), (float)(blocked.Y - mesh.Origin.Y),
                (float)(blocked.Z - mesh.Origin.Z)));
        Console.WriteLine($"Narrow obstacle: visible to renderer mesh={meshIncludesWitness}, triangles={mesh?.Triangles.Length ?? 0}, exact shadow={zones.IsBlind(blocked)}");
    }
    private static void CheckBlindZones(Action<bool, string> check)
    {
        var scene = new Scene3D(new(0, 0, 80, 60), new Building3D(new(2, 7, 4, 9), 0, 2),
            [new Building3D(new(12, 16, 15, 44), 0, 30)], upperElevation: 30,
            additionalRoofs: [new Building3D(new(2, 51, 4, 53), 0, 2)]);
        var result = new RadarPlacementSolver3D().Solve(scene, new() { RadarCount = 2, Radius = 38 },
            new() { CoverageStep = 2 }, new() { VerticalCoverageStep = 2 });
        check(result.Radars.Select(radar => radar.RoofIndex).Distinct().Count() == 2, "both roofs host a radar");
        var common = new SpatialBlindZones(result);
        var map = result.Coverage;
        int blindToBoth = 0, seenByOne = 0, outsideRange = 0, insideBuildings = 0, oneRangeOnly = 0;
        bool agreesWithVisibility = true;
        var samples = new List<(Point3D Cell, bool Blind)>();
        for (int z = 0; z < map.Layers; z++)
        {
            for (int y = 0; y < map.Rows; y++)
            for (int x = 0; x < map.Columns; x++)
            {
                var cell = map.GetCellCenter(x, y, z);
                bool observable = scene.IsObservable(cell);
                int inRange = result.Radars.Count(radar => cell.DistanceTo(radar.Position) <= radar.Radius);
                int visible = result.Radars.Count(radar => Visibility3D.CanObserve(scene, radar.Position, cell, radar.Radius));
                bool expected = observable && inRange > 0 && visible == 0;
                bool drawn = common.IsBlind(cell);
                agreesWithVisibility &= expected == drawn;
                if (observable && inRange == 2 && visible == 0 && blindToBoth++ == 0) samples.Add((cell, true));
                if (observable && inRange == 2 && visible == 1 && seenByOne++ == 0) samples.Add((cell, false));
                if (observable && inRange == 1 && visible == 0 && oneRangeOnly++ == 0) samples.Add((cell, true));
                if (observable && inRange == 0 && outsideRange++ == 0) samples.Add((cell, false));
                if (!observable && insideBuildings++ == 0) samples.Add((cell, false));
            }
        }

        check(blindToBoth > 0 && seenByOne > 0 && outsideRange > 0 && insideBuildings > 0,
            "the fixture exercises shared shadows, compensation by the second radar, free space outside range and buildings");
        check(oneRangeOnly > 0, "the fixture includes shadows in range of only one radar");
        check(agreesWithVisibility, "volume and slice predicate matches independent visibility checks");
        check(common.Surface is { Triangles.Length: > 0 }, "common blind cells produce a 3D surface");
        var mesh = common.Surface!;
        check(mesh.Vertices.All(v => common.IsBlind(new(mesh.Origin.X + v.X,
            mesh.Origin.Y + v.Y, mesh.Origin.Z + v.Z))),
            "each mesh vertex is blocked within at least one range and unseen by every radar");
        foreach (var (cell, blind) in samples)
        {
            var point = new Vector3((float)(cell.X - mesh.Origin.X),
                (float)(cell.Y - mesh.Origin.Y),
                (float)(cell.Z - mesh.Origin.Z));
            check(InsideSurface(mesh, point) == blind, "the rendered volume includes only shared blind cells");
        }
        check(ReferenceEquals(mesh, common.Surface), "the mesh is cached");
        CheckDepth(common, check);
        var descriptions = samples.Where(s => s.Blind).Select(s => common.DescribePoint(s.Cell)).ToArray();
        check(descriptions.Contains("Общая тень"), "the coordinate readout identifies a shared shadow");
        check(descriptions.Any(text => text.StartsWith("Общая тень") && text.Contains("1 из 2")),
            "a blocked point in a single range is labelled as a blind zone");
        check(common.DescribePoint(new(78, 30, 1)) == "Вне дальности всех радаров",
            "a point beyond every range is not labelled as a shadow");
        var apart = new RadarPlacementSolver3D().Solve(scene, new() { RadarCount = 2, Radius = 18 },
            new() { CoverageStep = 2 }, new() { VerticalCoverageStep = 2 });
        var separate = new SpatialBlindZones(apart);
        check(apart.Radars[0].Position.DistanceTo(apart.Radars[1].Position) > 36 &&
            separate.Surface is { Triangles.Length: > 0 }, "disjoint ranges still display obstructed regions");
        check(!separate.IsBlind(new(3, 30, 1)), "the gap between disjoint ranges remains clear");
    }

    private static void CheckDepth(SpatialBlindZones common, Action<bool, string> check)
    {
        var scene = new Scene("depth", SceneMode.ThreeD, new Box3D(new(0, 0, 0), new(80, 60, 30)),
            new SceneObject("roof", SceneObjectType.Kii, new Box3D(new(2, 7, 0), new(2, 2, 2))));
        var projection = new SceneProjection3D(scene, new Rect(0, 0, 800, 600), 1, default, 90, 15, 1);
        var screen = projection.ToScreen(21, 30, 12);
        float back = (float)projection.Depth(21, 30, 12);
        float front = back + 20;
        check(common.IsBlind(new(21, 30, 12)), "the back of the ray passes through a shared shadow");
        check(common.FindBlindDepth(projection, screen, front, front - 1) is null,
            "a building in front of the blind region stops the depth search");
        float? depth = common.FindBlindDepth(projection, screen, front, back);
        check(depth >= back && depth < front, "a clear front surface does not erase the blind volume behind it");
        var hit = projection.Unproject(screen, depth!.Value);
        check(common.IsBlind(new(hit.X, hit.Y, hit.Z)), "neither radar sees the recovered pixel");
    }

    private static bool InsideSurface(SpatialCoverageSurface mesh, Vector3 point)
    {
        // Наклонный луч не совпадает с рёбрами сетки.
        var direction = new Vector3(1, .13271f, .24199f);
        int intersections = 0;
        foreach (var (first, second, third) in mesh.Triangles)
        {
            var a = mesh.Vertices[first];
            var b = mesh.Vertices[second];
            var c = mesh.Vertices[third];
            var p = Vector3.Cross(direction, c - a);
            float determinant = Vector3.Dot(b - a, p);
            if (Math.Abs(determinant) < 1e-8f) continue;
            float u = Vector3.Dot(point - a, p) / determinant;
            if (u < 0 || u > 1) continue;
            var q = Vector3.Cross(point - a, b - a);
            float v = Vector3.Dot(direction, q) / determinant;
            if (v >= 0 && u + v <= 1 && Vector3.Dot(c - a, q) / determinant > 0)
                intersections++;
        }
        return intersections % 2 == 1;
    }

    private static void Capture(MainWindow window, string name)
    {
        var size = window.ClientSize;
        using var bitmap = new RenderTargetBitmap(new PixelSize((int)size.Width, (int)size.Height), new Vector(96, 96));
        bitmap.Render(window);
        using var output = File.Create(name);
        bitmap.Save(output, PngBitmapEncoderOptions.Default);
    }
}
