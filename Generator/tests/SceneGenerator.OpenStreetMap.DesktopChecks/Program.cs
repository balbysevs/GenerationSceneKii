using Avalonia.VisualTree;
using System.Reflection;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Interactivity;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using RadarPlacement.Core.Geometry;
using RadarPlacement.Core.Models;
using RadarPlacement.Core.Results;
using SceneGenerator.Core.Contracts;
using SceneGenerator.Core.Models;
using SceneGenerator.Desktop;
using SceneGenerator.Desktop.Controls;
using SceneGenerator.Desktop.Services;
using SceneGenerator.Desktop.ViewModels;
using SceneGenerator.Desktop.Views;
using SceneGenerator.OpenStreetMap;

int checks=0;var failures=new List<string>();
string artifacts=Path.Combine(AppContext.BaseDirectory,"artifacts");Directory.CreateDirectory(artifacts);
string temp=Path.Combine(Path.GetTempPath(),"osm-native-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(temp);
void Check(bool condition,string message){checks++;if(!condition)throw new Exception(message);}
async Task Wait(Func<bool> condition,string label){for(int i=0;i<1000;i++){if(condition()){await Task.Delay(70);return;}await Task.Delay(15);}throw new Exception("Timeout: "+label);}
if (args.Contains("--viewmodel-only"))
{
 try
 {
  await RunViewModelChecks();
  await CheckSession();
  await ScenePlacementChecks.RunAsync(temp, Check);
 }
 catch (Exception error) { failures.Add(error.ToString()); }
 Console.WriteLine(JsonSerializer.Serialize(new { checks, failures }, new JsonSerializerOptions { WriteIndented = true }));
 Directory.Delete(temp,true);
 return failures.Count == 0 ? 0 : 1;
}
var factory=typeof(App).Assembly.GetType("SceneGenerator.Desktop.Program")!.GetMethod("BuildAvaloniaApp",BindingFlags.Public|BindingFlags.Static)!;
var builder=(AppBuilder)factory.Invoke(null,null)!;
builder.AfterSetup(_=>{
 var desktop=(IClassicDesktopStyleApplicationLifetime)Application.Current!.ApplicationLifetime!;
 desktop.Startup+=(_,_)=>Dispatcher.UIThread.Post(async()=>{
  try
  {
   if (args.Length == 3 && args[0] is "--check-session" or "--check-session-single")
   {
    foreach (string file in new[] { "project.zip", "preferences.json" })
        File.Copy(Path.Combine(args[1], file), Path.Combine(temp, file));
    var window = (MainWindow)desktop.MainWindow!;
    var model = (MainViewModel)window.DataContext!;
    window.Width=1440;window.Height=795;window.Show();
    await model.StartSessionAsync(temp);
    window.GetVisualDescendants().OfType<TabControl>().Single().SelectedIndex=1;
    bool singleRadar = args[0] == "--check-session-single";
    if (singleRadar) model.RadarPlacement.RadarCount = 1;
    await model.RadarPlacement.CalculateCommand.ExecuteAsync(null);
    var result = model.RadarPlacement.SpatialPlacement?.Result ?? throw new Exception(model.RadarPlacement.Error);
    var viewport=window.FindControl<SceneView>("SceneViewport")!;
    object Field(object obj, string name) => obj.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(obj)!;
    void Set(string name,object value) => typeof(SceneView).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(viewport,value);
    viewport.FitScene();
    Set("_azimuth",-32d); Set("_elevation",14d); Set("_zoom",2.01); Set("_pan",new Vector(-90,-179));
    viewport.ZoomIn();viewport.ZoomOut();Set("_pan",new Vector(-90,-179));
    viewport.InvalidateVisual();
    await Capture(window,args[2]+".png");
    var zones=(SceneGenerator.Desktop.Controls.Rendering.SpatialBlindZones)Field(viewport,"_blindZones");
    if (!singleRadar) Check(zones.IsBlind(new(5000,5000,0)) && !zones.IsBlind(new(4471.6,3795.7,0)) && !zones.IsBlind(new(5000,0,0)), "corner, visible and out-of-range points");
    Console.WriteLine($"{model.SelectedScene!.Id} {zones.DescribePoint(new(5000,5000,0))} {zones.DescribePoint(new(4471.6,3795.7,0))}");
    var renderer = Field(viewport,"_renderer3D");
    var layer = Field(renderer,"_shadowLayer");
    var projection = (SceneGenerator.Desktop.Controls.Rendering.SceneProjection3D)Field(renderer,"_projection");
    var colors = (int[])layer.GetType().GetProperty("Colors")!.GetValue(layer)!;
    var depths = (float[])layer.GetType().GetProperty("Depth")!.GetValue(layer)!;
    int width = (int)Field(renderer,"_width"), pixels=0, bad=0,single=0,corner=0;
    var sx=(double)Field(renderer,"_scaleX");
    var sy=(double)Field(renderer,"_scaleY");
    for (int i=0;i<colors.Length;i++) if (colors[i]!=0)
    {
        pixels++;
        var p=projection.Unproject(new Point(projection.Plot.X+(i%width+.5)/sx,projection.Plot.Y+(i/width+.5)/sy),depths[i]);
        var target=new Point3D(p.X,p.Y,Math.Max(p.Z,result.Scene.GroundElevation));
        int reach=result.Radars.Count(r=>target.DistanceTo(r.Position)<=r.Radius);
        if(reach==1) single++;
        if(p.X>4700 && p.Y>4700) corner++;
        if(!result.Scene.IsObservable(target)||reach==0||result.Radars.Any(r=>Visibility3D.CanObserve(result.Scene,r.Position,target,r.Radius))) bad++;
    }
    Console.WriteLine($"Actual shadow pixels {pixels}, bad {bad}, single {single}, corner {corner}");
    Check(pixels>0 && single>0 && (singleRadar || corner>0) && bad==0,"volume pixels");
    viewport.ShowRadioShadows=false;viewport.ShowCoverageVolume=false;viewport.ShadowHeight=singleRadar ? 450 : 24;viewport.ShowShadowSlice=true;
    await Capture(window,args[2]+"-slice.png");
    var sliceProjection = (SceneGenerator.Desktop.Controls.Rendering.SceneProjection3D)Field(renderer,"_projection");
    double sliceHeight = (double)Field(renderer,"_sliceElevation");
    using var noSlice = new SceneGenerator.Desktop.Controls.Rendering.Scene3DRenderer();
    noSlice.Update(viewport.Scene!, sliceProjection, (Color)Field(renderer,"_kiiColor"),
        (Color)Field(renderer,"_obstacleColor"));
    var slicePixels = (int[])Field(renderer,"_pixels");
    var originalPixels = (int[])Field(noSlice,"_pixels");
    var opaqueDepth = (float[])Field(noSlice,"_depth");
    width = (int)Field(renderer,"_width");
    sx = (double)Field(renderer,"_scaleX");
    sy = (double)Field(renderer,"_scaleY");
    int changed = 0, hiddenByOne = 0, unexpectedSlice = 0, missingSlice = 0, expectedSlice = 0;
    for (int y = 0; y < slicePixels.Length / width; y++)
    {
        double screenY = sliceProjection.Plot.Y + (y + .5) / sy;
        var planeDepth = sliceProjection.DepthOnHorizontalPlane(screenY, sliceHeight);
        for (int x = 0; x < width; x++)
        {
            int i = y * width + x;
            bool painted = slicePixels[i] != originalPixels[i];
            if (painted) changed++;
            if (planeDepth < opaqueDepth[i])
            {
                if (painted) unexpectedSlice++;
                continue;
            }

            var screen = new Point(sliceProjection.Plot.X + (x + .5) / sx, screenY);
            var p = sliceProjection.Unproject(screen, planeDepth);
            var target = new Point3D(p.X, p.Y, sliceHeight);
            int reach = result.Radars.Count(r => target.DistanceTo(r.Position) <= r.Radius);
            bool expected = reach > 0 && result.Scene.IsObservable(target) &&
                !result.Radars.Any(r => Visibility3D.CanObserve(result.Scene, r.Position, target, r.Radius));
            if (expected) expectedSlice++;
            if (expected && !painted) missingSlice++;
            if (!expected && painted) unexpectedSlice++;
            if (painted && reach == 1) hiddenByOne++;
        }
    }
    Console.WriteLine($"Actual slice pixels {changed}, expected {expectedSlice}, extra {unexpectedSlice}, missing {missingSlice}, single {hiddenByOne}");
    Check(changed > 0 && hiddenByOne > 0 && unexpectedSlice == 0 && missingSlice == 0, "slice pixels");
   }
   else if (args.Contains("--inspect-thin-shadow"))
    OverlayPresentationChecks.InspectThinShadow(Check);
   else if (args.Contains("--overlay-ui-only"))
    await OverlayPresentationChecks.RunAsync((MainWindow)desktop.MainWindow!, Check, artifacts);
   else
    await Run(desktop);
  }
  catch(Exception e){failures.Add(e.ToString());}
  finally{
   string result=JsonSerializer.Serialize(new{checks,failures},new JsonSerializerOptions{WriteIndented=true});
   Console.WriteLine(result);File.WriteAllText(Path.Combine(artifacts,"summary.json"),result);
   if(Directory.Exists(temp))Directory.Delete(temp,true);
   desktop.Shutdown(failures.Count==0?0:1);
  }
 });
});
return builder.StartWithClassicDesktopLifetime(args);

async Task RunViewModelChecks()
{
 string example = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../../docs/examples/territory-demo.osm-project.json"));
 var model = new OsmImportViewModel(new SlowProvider(), () => Task.FromResult<string?>(example));
 // Issue #12: do not mention a previous result before the first successful OSM load.
 var emptyOsm = new OsmImportViewModel(new SlowProvider(), () => Task.FromResult<string?>(null));
 emptyOsm.LatitudeText = "abc";
 await emptyOsm.LoadOnlineCommand.ExecuteAsync(null);
 Check(emptyOsm.HasErrors && emptyOsm.StatusText == "Импорт не выполнен.",
     "first failed OSM load does not report preserving a previous result: " + emptyOsm.StatusText);
 ISceneSource? result = null;
 int delivered = 0;
 model.SceneReady += source => { result = source; delivered++; };
 await model.OpenFileCommand.ExecuteAsync(null);
 Check(model.Buildings.Count == 4 && model.SelectedBuilding?.Id == "way/1", "demo opens with its saved KII");
 Check(model.CreateSceneCommand.CanExecute(null), "demo can be used immediately after opening");
 var searchModel = new OsmImportViewModel(new SlowProvider(), () => Task.FromResult<string?>(null));
 var original = model.Buildings[0].Building;
 var testBuildings = Enumerable.Range(1, 50000).Select(i => new OsmBuildingItemViewModel(original with {
     Name = "Магазин", Street = i == 43210 ? "Берёзовая улица" : "Лесная улица", HouseNumber = i.ToString(), Id = $"way/{i}"
 })).ToArray();
 searchModel.Buildings = testBuildings;
 testBuildings[0].IsKii = true;
 testBuildings[1].Included = false;
 searchModel.BuildingSearch = "  БЕРЕЗОВАЯ, 43210  ";
 Check(searchModel.VisibleBuildings.Single() == testBuildings[43209], "find a named building by street and house in 50k");
 searchModel.BuildingSearch = "магазин way/43210";
 Check(searchModel.VisibleBuildings.Single() == testBuildings[43209], "search title and id");
 searchModel.BuildingSearch = "несуществующая";
 Check(searchModel.VisibleBuildings.Count == 0 && searchModel.KiiCount == 1, "empty results keep selected KIIs");
 searchModel.SelectOnMap(testBuildings[1]);
 Check(!searchModel.HasSearch && searchModel.VisibleBuildings.Count == 50000 && !testBuildings[1].Included,
       "map restores list without changing exclusions");
 searchModel.BuildingSearch = "лесная";
 searchModel.Buildings = model.Buildings;
 Check(!searchModel.HasSearch && searchModel.VisibleBuildings.Count == 4, "new territory resets filter");
 Check(model.QualityText.Contains("Предупреждений: 1"), "quality warnings remain visible before import");
 await model.CreateSceneCommand.ExecuteAsync(null);
 Check(delivered == 1 && result is not null && model.ErrorMessage == "", "using demo delivers a scene without an extra acknowledgement");
 model.LatitudeText = " 0.0001 ";
 model.LongitudeText = "-0,0002";
 Check(model.Latitude == .0001m && model.Longitude == -.0002m && model.AreaChanged &&
     !model.CreateSceneCommand.CanExecute(null), "mixed coordinate separators invalidate old area");
 model.LatitudeText = "1.2,3";
 await model.LoadOnlineCommand.ExecuteAsync(null);
 Check(model.HasErrors && model.AreaChanged && model.Latitude is null, "invalid coordinate never falls back to prior value");
 model.Latitude = 0; model.Longitude = 0;
 await model.OpenFileCommand.ExecuteAsync(null);
 Check(!model.AreaChanged && model.CreateSceneCommand.CanExecute(null), "reloading restores the saved area");
 var scene = result!.GetScenes().Single();
 Check(scene.Objects.Count == 3 && scene.Objects[0].Id == "way/1" && scene.Bounds.Height == 75, "demo retains exclusions, selected KII and manual height");
 Check(model.QualityText.Contains("Предупреждений: 1"), "nonblocking quality summary is preserved");
 model.SelectedBuilding!.TopHeight = 0;
 await model.CreateSceneCommand.ExecuteAsync(null);
 Check(delivered == 1 && model.HasErrors, "invalid geometry still prevents transfer and explains why");
 model.SelectedBuilding.TopHeight = 75;
 await model.CreateSceneCommand.ExecuteAsync(null);
 Check(delivered == 2 && !model.HasErrors, "correcting height makes the next attempt succeed");
 model.SelectedBuilding.Included = false;
 await model.CreateSceneCommand.ExecuteAsync(null);
 Check(delivered == 2 && !model.CreateSceneCommand.CanExecute(null) && model.KiiCount == 0, "excluding last KII disables transfer and clears role");
 model.SelectedBuilding.Included = true;
 model.SelectedBuilding = null;
 Check(!model.CreateSceneCommand.CanExecute(null), "missing KII keeps use command disabled");
 Check(model.CreateSceneHint.Contains("Отметьте"), "disabled use command has a visible KII selection hint");

 var first = model.Buildings.Single(b => b.Id == "way/1");
 var second = model.Buildings.Single(b => b.Id == "way/2");
 first.IsKii = true; second.IsKii = true;
 Check(model.SelectedBuilding is null && model.KiiCount == 2 && model.CreateSceneCommand.CanExecute(null), "KII roles independent of inspector selection");
 await model.CreateSceneCommand.ExecuteAsync(null);
 Check(result!.GetScenes().Single().KiiObjects.Count == 2 && delivered == 3, "viewmodel delivers every marked KII");
 second.Included = false;
 Check(!second.IsKii && model.KiiCount == 1, "excluding a KII clears its role");
 second.IsKii = true;
 Check(second.Included && model.KiiCount == 2, "marking excluded building as KII includes it");


 string overlapJson = JsonSerializer.Serialize(new { elements = new object[] {
     new { type="way", id=11, tags=new { building="yes", height="18" }, geometry=new[] {
         new { lat=-.002, lon=-.002 }, new { lat=-.002, lon=-.001 }, new { lat=-.001, lon=-.001 }, new { lat=-.001, lon=-.002 }, new { lat=-.002, lon=-.002 } } },
     new { type="way", id=12, tags=new { building="yes", height="300" }, geometry=new[] {
         new { lat=-.002, lon=-.002 }, new { lat=-.002, lon=-.001 }, new { lat=-.001, lon=-.001 }, new { lat=-.001, lon=-.002 }, new { lat=-.002, lon=-.002 } } }
 } });
 string overlapPath=Path.Combine(temp,"overlap.json");await File.WriteAllTextAsync(overlapPath,overlapJson);
 var overlapModel = new OsmImportViewModel(new SlowProvider(),()=>Task.FromResult<string?>(overlapPath)){Latitude=0,Longitude=0};
 ISceneSource? overlapResult=null;overlapModel.SceneReady+=source=>overlapResult=source;
 await overlapModel.OpenFileCommand.ExecuteAsync(null);
 overlapModel.SelectedBuilding=overlapModel.Buildings.Single(b=>b.Id=="way/11");
 overlapModel.SelectedBuilding.IsKii=true;
 await overlapModel.CreateSceneCommand.ExecuteAsync(null);
 Check(overlapResult is OsmSceneSource resultSource && resultSource.SkippedBuildings.Count==1 && !overlapModel.HasErrors,"Use Scene completes after excluding overlap");
 Check(!overlapModel.Buildings.Single(b=>b.Id=="way/12").Included && overlapModel.SelectedBuilding.Included,"only conflicting obstacle unchecked, KII retained");
 var main=new MainViewModel(new Folder(temp),new Confirm(),new Settings(),new ReadyDialog(overlapResult!));
 await main.ImportOsmCommand.ExecuteAsync(null);
 Check(main.Scenes.Count==1 && main.StatusText.Contains("исключено") && !main.HasErrors,"main window receives scene and displays exclusion count");
}

async Task CheckSession()
{
 var dir = Path.Combine(temp, "session");
 var picker = new NamedPicker(Path.Combine(temp, "Сцена Ярославль.json"));
 var vm = new MainViewModel(picker);
 await vm.StartSessionAsync(dir);
 vm.SceneWidth = 11000;
 vm.RadarPlacement.Radius = 5000;
 await vm.DemoCommand.ExecuteAsync(null);
 Check(vm.Scenes.Count == 3 && vm.SelectedScene?.KiiObjects.Count == 2, "three offline scenes: " + vm.ErrorMessage);
 await vm.SaveSelectedCommand.ExecuteAsync(null);
 Check(File.Exists(picker.Path) && vm.ExportFolder == temp, "native picker path used for scene");
 await vm.RadarPlacement.CalculateCommand.ExecuteAsync(null);
 Check(vm.RadarPlacement.SpatialPlacement?.Result.Scene.Roofs.Count == 2, "OSM roofs in 3D demo: " + vm.RadarPlacement.Error);
 Check(vm.StatusText == "Расчёт завершён.", "solver completion updates main status bar: " + vm.StatusText);
 picker.Path = Path.Combine(temp, "Результат расчёта.json");
 await vm.RadarPlacement.SaveCommand.ExecuteAsync(null);
 Check(File.Exists(picker.Path), "native picker path used for result: " + vm.RadarPlacement.Error);
 var original = File.ReadAllText(picker.Path);
 try { await ExportFiles.SaveAsAsync(picker.Path, _ => throw new IOException("test")); }
 catch(IOException) { }
 Check(File.ReadAllText(picker.Path) == original, "failed replacement preserves original");
 vm.SelectedScene = vm.Scenes[1];
 await vm.FlushSessionAsync();
 var next = new MainViewModel();
 await next.StartSessionAsync(dir);
 Check(next.Scenes.Count == 3 && next.SelectedScene?.Id == vm.SelectedScene.Id && next.SceneWidth == 11000 &&
     next.RadarPlacement.Radius == 5000, "restore selection, generator and solver: " + next.ErrorMessage);
 next.SelectedScene = next.Scenes[0];
 Check(next.Projector != null && next.SelectedScene.KiiObjects.Count == 2 && next.RadarPlacement.CalculateCommand.CanExecute(null),
     "restore OSM georeference and selected roofs");
 await next.FlushSessionAsync();
 var projector = new LocalCoordinateProjector(new() { Length = 10000, Width = 10000 });
 var geo = projector.Unproject(projector.Project(57.657889, 39.84246));
 Check(Math.Abs(geo.Latitude - 57.657889) < 1e-8 && Math.Abs(geo.Longitude - 39.84246) < 1e-8, "WGS84 inverse");
    // Issue #9: preserve 3D heights after closing in 2D mode.
    var heightsDir = Path.Combine(temp, "session-heights");
    var heightsVm = new MainViewModel();
    await heightsVm.StartSessionAsync(heightsDir);
    heightsVm.IsThreeD = true;
    heightsVm.SceneLength = 12600;
    heightsVm.SceneHeight = 46;
    heightsVm.KiiHeight = 28;
    heightsVm.ObstacleMinHeight = 5;
    heightsVm.ObstacleMaxHeight = 35;
    await heightsVm.FlushSessionAsync();
    heightsVm.IsThreeD = false;
    await heightsVm.FlushSessionAsync();
    var restoredHeightsVm = new MainViewModel();
    await restoredHeightsVm.StartSessionAsync(heightsDir);
    Check(!restoredHeightsVm.IsThreeD && restoredHeightsVm.SceneLength == 12600,
        "restores 2D mode and scene length");
    restoredHeightsVm.IsThreeD = true;
    Check(restoredHeightsVm.SceneHeight == 46 && restoredHeightsVm.KiiHeight == 28 &&
        restoredHeightsVm.ObstacleMinHeight == 5 && restoredHeightsVm.ObstacleMaxHeight == 35,
        "restores 3D heights after closing in 2D mode");

    // Switching 3D -> 2D before the debounce flush must also preserve heights.
    var fastDir = Path.Combine(temp, "session-heights-fast");
    var fastVm = new MainViewModel();
    await fastVm.StartSessionAsync(fastDir);
    fastVm.IsThreeD = true;
    fastVm.SceneHeight = 48;
    fastVm.KiiHeight = 26;
    fastVm.IsThreeD = false;
    await fastVm.FlushSessionAsync();
    var restoredFastVm = new MainViewModel();
    await restoredFastVm.StartSessionAsync(fastDir);
    restoredFastVm.IsThreeD = true;
    Check(restoredFastVm.SceneHeight == 48 && restoredFastVm.KiiHeight == 26,
        "restores 3D heights when switching to 2D before flushing");
}

void CheckScale()
{
 using var layer = new SceneGenerator.Desktop.Controls.Rendering.FootprintLayer();
 foreach (double scale in new[] { 1, 1.25, 1.5, 2 })
 {
  using var bitmap = new RenderTargetBitmap(new PixelSize(401, 303), new Vector(96, 96));
  using (var ctx = bitmap.CreateDrawingContext(true))
   layer.Draw(ctx, new Size(401,303), new Matrix(.025,0,0,-.025,75,275), 17186, scale,
       buffer => buffer.DrawRectangle(Brushes.Red, null, new Rect(8000,8000,800,800)));
  var data = new int[401 * 303];
  var pin = System.Runtime.InteropServices.GCHandle.Alloc(data, System.Runtime.InteropServices.GCHandleType.Pinned);
  try { bitmap.CopyPixels(new PixelRect(0,0,401,303),pin.AddrOfPinnedObject(),data.Length * 4,401 * 4); }
  finally { pin.Free(); }
  Check(data[65*401+285] != 0 && data[65*401+270] == 0 && data[65*401+300] == 0 &&
      data[50*401+285] == 0 && data[80*401+285] == 0, $"DPI {scale} agrees with the map grid");
 }
}

async Task Run(IClassicDesktopStyleApplicationLifetime desktop)
{
 var main=(MainWindow)desktop.MainWindow!;await Task.Delay(150);
 void CheckCaption(Window target)
 {
     Check(target.WindowDecorations == WindowDecorations.Full && !target.ExtendClientAreaToDecorationsHint &&
         target.CanMinimize && target.CanMaximize && target.CanResize, "the native window has the standard caption controls");
     if (OperatingSystem.IsWindows())
     {
         var handle = target.TryGetPlatformHandle()!;
         int style = NativeWindow.GetWindowLong(handle.Handle, -16);
         const int captionAndButtons = 0x00C00000 | 0x00080000 | 0x00020000 | 0x00010000;
         Check((style & captionAndButtons) == captionAndButtons, "Win32 style includes caption, close, minimize and maximize");
     }
 }
 CheckCaption(main);
 CheckScale();
 // Необязательная проверка на локальном ответе Overpass 10 × 10 км.
 string city = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../docs/examples/city-10km.overpass.json"));
 if (File.Exists(city))
 {
     var cityVm = new OsmImportViewModel(new SlowProvider(), () => Task.FromResult<string?>(city))
         { AreaLength = 10000, AreaWidth = 10000 };
     var cityWindow = new OsmImportWindow(main) { DataContext = cityVm };
     cityWindow.Show(main);
     await cityVm.OpenFileCommand.ExecuteAsync(null);
     Check(cityVm.Buildings.Count > 500, "local city contains enough buildings to exercise the cached layer");
     await Capture(cityWindow, "city.png");
     cityWindow.Close();
 }
 Check(((MainViewModel)main.DataContext!).ImportOsmCommand.CanExecute(null),"App connects real OSM dialog");
 var dialog=new Dialog(main,temp);
 var vm=new MainViewModel(new Folder(temp),new Confirm(),new Settings(),dialog){SceneCount=2,ObstacleCount=3};
 main.DataContext=vm;await vm.GenerateCommand.ExecuteAsync(null);
 var old=vm.Scenes;
 Check(old.Count==2,"legacy generation still works");
 var task=vm.ImportOsmCommand.ExecuteAsync(null);
 await Wait(()=>dialog.Window?.IsVisible==true,"owned import window");
 Check(vm.IsWorkingWithSettings&&!vm.GenerateCommand.CanExecute(null)&&!vm.ImportOsmCommand.CanExecute(null),"main commands locked during import");
 var model=dialog.Model!;var window=dialog.Window!;
 CheckCaption(window);
 WindowSizing.FitToWorkArea(window, 1366, 728, 1.25);
 Check(window.Width <= 1061 && window.Height <= 519 && window.MinHeight <= window.Height &&
     window.MinWidth <= window.Width, "OSM fits a scaled 1366x768 desktop with taskbar");
 window.Width = 1000; window.Height = 800;
 await model.LoadOnlineCommand.ExecuteAsync(null);
 Check(model.Buildings.Count==4&&model.SelectedBuilding is null,"four imported buildings and explicit KII selection");
 Check(model.QualityText.Contains("по умолчанию: 1"),"height quality shown");
 var preview=window.GetLogicalDescendants().OfType<OsmBuildingsPreview>().Single();
 Check(ReferenceEquals(preview.Buildings,model.Buildings)&&preview.AreaLength==1000,"preview bindings");
 var latInput=window.FindControl<TextBox>("LatitudeInput")!;
 var lonInput=window.FindControl<TextBox>("LongitudeInput")!;
 latInput.Text="0.0001"; lonInput.Text="-0,0002";
 Check(model.AreaChanged && !model.SaveProjectCommand.CanExecute(null), "old preview is marked stale");
 await model.LoadOnlineCommand.ExecuteAsync(null);
 Check(!model.AreaChanged && model.Latitude==.0001m && model.Longitude==-.0002m &&
       ReferenceEquals(preview.Buildings,model.Buildings) && !model.HasErrors,"both separators reach the imported document and preview");
 latInput.Text="0"; lonInput.Text="0";
 await model.LoadOnlineCommand.ExecuteAsync(null);
 var list=window.GetLogicalDescendants().OfType<ListBox>().Single();
 list.SelectedIndex=model.Buildings.ToList().FindIndex(b=>b.Id=="way/1");await Task.Delay(80);
 Check(model.SelectedBuilding?.Id=="way/1"&&preview.SelectedBuilding?.Id=="way/1","list selection synchronizes preview and KII");
 var target=model.Buildings.Single(b=>b.Id=="way/2");
 var centre=target.Building.Footprint.GetCenterPoint();
 Check(window.WindowDecorations == WindowDecorations.Full && main.WindowDecorations == WindowDecorations.Full,
     "both windows request system decorations");
 double scale=Math.Min((preview.Bounds.Width-24)/preview.AreaLength,(preview.Bounds.Height-24)/preview.AreaWidth);
 var click=new Point(preview.Bounds.Width/2+(centre.X-preview.AreaLength/2)*scale,
     preview.Bounds.Height/2-(centre.Y-preview.AreaWidth/2)*scale);
 var pointer=new Avalonia.Input.Pointer(1,PointerType.Mouse,true);
 Point InWindow(Point p) => preview.TranslatePoint(p,window)!.Value;
 void Input(string name, PointerEventArgs args) =>
     typeof(OsmBuildingsPreview).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(preview,[args]);
 void Press(Point p) => Input("OnPointerPressed",new PointerPressedEventArgs(preview,pointer,window,InWindow(p),0,
     new PointerPointProperties(RawInputModifiers.LeftMouseButton,PointerUpdateKind.LeftButtonPressed),KeyModifiers.None,1));
 void Release(Point p) => Input("OnPointerReleased",new PointerReleasedEventArgs(preview,pointer,window,InWindow(p),0,
     new PointerPointProperties(RawInputModifiers.None,PointerUpdateKind.LeftButtonReleased),KeyModifiers.None,MouseButton.Left));
 Input("OnPointerWheelChanged",new PointerWheelEventArgs(preview,pointer,window,InWindow(click),0,new PointerPointProperties(),KeyModifiers.None,new Vector(0,3)));
 Check(preview.ZoomText!="100%", "wheel zooms near cursor");
 var moved = click + new Vector(25, 16);
 Press(click);
 Input("OnPointerMoved",new PointerEventArgs(InputElement.PointerMovedEvent,preview,pointer,window,InWindow(moved),0,
     new PointerPointProperties(RawInputModifiers.LeftMouseButton,PointerUpdateKind.Other),KeyModifiers.None));
 Release(moved);
 Check(model.SelectedBuilding?.Id=="way/1", "dragging keeps previous selection");
 await Capture(window,"osm-moved.png");
 Press(moved);
 Release(moved);
 await Task.Delay(40);
 Check(model.SelectedBuilding?.Id=="way/2",$"clicking footprint selects KII through binding; vm={model.SelectedBuilding?.Id}; preview={preview.SelectedBuilding?.Id}; click={click}; bounds={preview.Bounds}; centre={centre}; enabled={preview.IsEffectivelyEnabled}");
 preview.FocusSelected();
 Check(preview.ZoomText!="100%", "focus zooms in");
 preview.FitScene();
 Check(preview.ZoomText=="100%", "map reset");
 var search = window.FindControl<TextBox>("BuildingSearch")!;
 search.Text="way/1";
 await Task.Delay(50);
 Check(list.ItemCount==1 && preview.Buildings!.Count==4, "search keeps all map footprints");
 model.SelectOnMap(target);
 await Task.Delay(50);
 Check(list.ItemCount==4 && ReferenceEquals(list.SelectedItem,target), "a map pick outside results clears search");
 list.SelectedIndex=model.Buildings.ToList().FindIndex(b=>b.Id=="way/1");await Task.Delay(40);
 Check(preview.SelectedBuilding?.Id=="way/1","preview binding survives direct pointer selection");
 Check(ReferenceEquals(vm.Scenes,old),"old series preserved before commit");
 Check(model.QualityText.Contains("Предупреждений: 1"),"quality summary remains available without blocking scene use");
 model.SelectedBuilding!.TopHeight=75;
 var kiiChecks=window.GetVisualDescendants().OfType<CheckBox>().Where(c => c.Content?.ToString()=="КИИ").ToArray();
 Check(kiiChecks.Length>=2,"KII role checkboxes displayed in native list");
 foreach(var role in kiiChecks.Where(c => c.DataContext is OsmBuildingItemViewModel b && b.Id is "way/1" or "way/2")) role.IsChecked=true;
 Check(model.KiiCount==2,"native role checkboxes update multi selection");
 Application.Current!.RequestedThemeVariant=ThemeVariant.Dark;await Task.Delay(80);
 await Capture(window,"osm-dark.png");
 Application.Current.RequestedThemeVariant=ThemeVariant.Light;await Task.Delay(80);await Capture(window,"osm-light.png");
 window.Width=1000;window.Height=800;await Task.Delay(70);await Capture(window,"osm-minimum.png");
 var scroll = window.FindControl<ScrollViewer>("WindowScroll")!;
 Check(scroll.Extent.Height <= scroll.Viewport.Height + 1, "OSM keeps actions on screen at 1000x800");
 Check(preview.Bounds.Width>400&&preview.Bounds.Height>50,"preview usable at minimum window size");
 await model.SaveProjectCommand.ExecuteAsync(null);
 Check(File.Exists(Path.Combine(temp,"review.osm-project.json")),"save reviewed project through native window model");
 await model.CreateSceneCommand.ExecuteAsync(null);await task;
 Check(!vm.IsWorkingWithSettings&&vm.Scenes.Count==1,"import replaces series only after success");
 Check(vm.SelectedScene!.Objects[0].Id=="way/1"&&vm.SelectedScene.KiiObjects.Count==2&&vm.SelectedScene.Bounds.Height==75,"chosen KII and manual height transferred");
 var viewer=main.FindControl<SceneView>("SceneViewport")!;await Task.Delay(80);
 Check(ReferenceEquals(viewer.Scene,vm.SelectedScene)&&viewer.Has3DScene,"existing 3D viewer consumes imported Scene");
 viewer.FocusKii();
 await Task.Delay(100);
 using (var png = File.Create(Path.Combine(artifacts,"view.png"))) MainWindow.SavePng(viewer, png);
 Check(File.ReadAllBytes(Path.Combine(artifacts,"view.png")).Take(4).SequenceEqual(new byte[] {137,80,78,71}), "PNG saved");
 viewer.OnlyKii=true;
 await Task.Delay(60);
 viewer.OnlyKii=false;
 Check(vm.SelectedScene.KiiObjects.SelectMany(o=>o.Geometry.GetBasePoints().Concat(o.Geometry.GetRoofPoints())).All(p=>viewer.TryProjectPoint(p,out var screen)&&screen.X>=0&&screen.Y>=0&&screen.X<=viewer.Bounds.Width&&screen.Y<=viewer.Bounds.Height),"focus keeps both KII within viewport");
 await vm.SaveAllCommand.ExecuteAsync(null);
 using(var export=JsonDocument.Parse(File.ReadAllText(Path.Combine(temp,"scene-000001.json"))))
  Check(export.RootElement.GetProperty("source").GetProperty("type").GetString()=="openstreetmap","same exporter emits OSM source");
 Check(vm.RadarPlacement.CalculateCommand.CanExecute(null),"multi-KII solver available");
 await vm.RadarPlacement.CalculateCommand.ExecuteAsync(null);
 Check(vm.RadarPlacement.SpatialPlacement?.Result.Scene.Roofs.Count == 2, "both OSM roofs reach spatial solver: " + vm.RadarPlacement.Error);
 string originalPath = Path.Combine(temp, "scene-000001.json");
 string originalJson = File.ReadAllText(originalPath);
 File.WriteAllText(originalPath, "existing file");
 await vm.SaveSelectedCommand.ExecuteAsync(null);
 string copyPath = Path.Combine(temp, "scene-000001 (2).json");
 Check(File.ReadAllText(originalPath) == "existing file" && File.ReadAllText(copyPath) == originalJson
     && vm.StatusText.Contains(Path.GetFileName(copyPath)), "single export preserves existing file and reports the new name");
 Directory.CreateDirectory(Path.Combine(temp, "scene-000001 (3).json"));
 await vm.SaveAllCommand.ExecuteAsync(null);
 Check(File.ReadAllText(Path.Combine(temp, "scene-000001 (4).json")) == originalJson && vm.ErrorMessage == "",
     "save all skips files and directories with matching names");
 var imported=vm.Scenes;
 task=vm.ImportOsmCommand.ExecuteAsync(null);await Wait(()=>dialog.Window?.IsVisible==true,"reopen import");
 model=dialog.Model!;window=dialog.Window!;
 await model.OpenFileCommand.ExecuteAsync(null);
 Check(model.SelectedBuilding?.Id=="way/1"&&model.SelectedBuilding.TopHeight==75&&model.KiiCount==2,"saved project restores KII and edited height");
 Check(model.Latitude==0&&model.Longitude==0,"saved project restores its coordinates instead of current form");
 model.IsThreeD=false;
 await model.CreateSceneCommand.ExecuteAsync(null);await task;
 Check(vm.SelectedScene!.Mode==SceneMode.TwoD&&vm.SelectedScene.Objects.All(o=>o.Geometry.Height==0),"2D import through same window");
 imported=vm.Scenes;
 task=vm.ImportOsmCommand.ExecuteAsync(null);await Wait(()=>dialog.Window?.IsVisible==true,"third dialog");
 model=dialog.Model!;window=dialog.Window!;
 var loading=model.LoadOnlineCommand.ExecuteAsync(null);model.Cancel();await loading;
 Check(model.Buildings.Count==0&&!model.IsBusy&&model.StatusText.Contains("отменена"),"load cancellation");
 window.Close();await task;
 Check(ReferenceEquals(vm.Scenes,imported)&&vm.CanEditSettings,"cancelled dialog preserves previous scenes");
 await vm.GenerateCommand.ExecuteAsync(null);
 Check(vm.Scenes.Count==2&&vm.SelectedScene!.Objects.Count==4,"random generator still works after OSM mode");
 main.Width=1100;main.Height=650;await Task.Delay(60);
 var osmButton=main.GetLogicalDescendants().OfType<Button>().Single(b=>b.Content is string t&&t=="Территория OSM");
 Check(osmButton.IsEffectivelyVisible&&osmButton.Bounds.Width>100,"OSM entry remains visible at minimum main size");
 await Capture(main,"main-with-osm.png");

 vm.IsThreeD = false;
 vm.ObstacleCount = 20;
 await vm.GenerateCommand.ExecuteAsync(null);
 var tabs = main.GetVisualDescendants().OfType<TabControl>().Single();
 tabs.SelectedIndex = 1;
 await Wait(() => main.GetVisualDescendants().OfType<ScenePlacementPanel>().Any(p => p.IsEffectivelyVisible), "solver tab");
 var panel = main.GetVisualDescendants().OfType<ScenePlacementPanel>().Single();
 var calculate = panel.GetVisualDescendants().OfType<Button>().Single(b => b.Content is "Рассчитать");
 Check(calculate.IsEffectivelyEnabled && ReferenceEquals(calculate.Command, vm.RadarPlacement.CalculateCommand), "solver button receives the selected 2D scene");
 vm.RadarPlacement.RadarCount = 10;
 vm.RadarPlacement.Radius = 5000;
 await vm.RadarPlacement.CalculateCommand.ExecuteAsync(null);
 Check(viewer.Placement is { } placed && ReferenceEquals(placed.Scene, viewer.Scene), "viewport binds the matching placement and coverage");
 await Capture(main, "main-with-placement.png");
 var radarSelector = main.FindControl<ComboBox>("RadarSelector")!;
 Check(radarSelector.IsEffectivelyVisible, "radar selector is visible next to the scene");
 radarSelector.SelectedIndex = 2;
 await Wait(() => viewer.SelectedRadarIndex == 2, "2D selection reaches viewport");
 Check(vm.RadarPlacement.SelectedRadarIndex == 2, "selecting a 2D radar updates the view model and viewport");
 viewer.ZoomIn();
 viewer.ZoomIn();
 await Capture(main, "main-with-placement-zoomed.png");

 vm.IsThreeD = true;
 await vm.GenerateCommand.ExecuteAsync(null);
 Check(viewer.HeightMultiplier == 1 && vm.RadarPlacement.OpenSky, "new 3D scenes start with true height scale and open sky");
 vm.RadarPlacement.RadarCount = 1;
 vm.RadarPlacement.Radius = 3000;
 await vm.RadarPlacement.CalculateCommand.ExecuteAsync(null);
 Check(vm.RadarPlacement.SpatialPlacement?.Result.Coverage.IsUnbounded == true && !vm.RadarPlacement.HasError &&
     viewer.CoverageLabel == "Купол дальности", "a freshly generated 3D scene displays the open-sky range dome");
 vm.RadarPlacement.RadarCount = 2;
 vm.RadarPlacement.Radius = 3000;
 vm.RadarPlacement.OpenSky = true;
 vm.RadarPlacement.VerticalStep = 200;
 vm.RadarPlacement.CoverageStep = 200;
 Check(calculate.IsEffectivelyEnabled && viewer.Is3DActive, "selected 3D scene enables calculator and volume viewport");
 await vm.RadarPlacement.CalculateCommand.ExecuteAsync(null);
 Check(viewer.SpatialPlacement is { } spatial && ReferenceEquals(spatial.Scene, viewer.Scene) && spatial.Result.Coverage.CoveredVolume > 0,
     "viewport binds the matching 3D volume and towers");
 Check(viewer.HasShadowSlice && viewer.ShowRadioShadows, "a 3D result enables the radio shadow slice");
 OverlayPresentationChecks.CheckRisingShadow(Check);
 bool hasBlindZones = new SceneGenerator.Desktop.Controls.Rendering.SpatialBlindZones(viewer.SpatialPlacement!.Result).Surface is not null;
 await Wait(() => viewer.HasVolumetricShadows == hasBlindZones, "the viewport displays the common blind zones of the solved scene");
 await Capture(main, "main-with-spatial-placement.png");
 radarSelector.SelectedIndex = 1;
 await Wait(() => viewer.SelectedRadarIndex == 1, "selected 3D radar");
 Check(vm.RadarPlacement.SelectedRadarIndex == 1, "selecting a 3D radar updates the view model and viewport");
 await Capture(main, "main-with-single-radar.png");
 var savedPlacement = viewer.SpatialPlacement!;
 viewer.Show3D = false;
 var overlayField = typeof(SceneView).GetField("_coverageOverlay", BindingFlags.Instance | BindingFlags.NonPublic)!;
 await Wait(() => overlayField.GetValue(viewer) is Geometry, "top view draws the selected spatial radar coverage");
 Check(!viewer.Is3DActive && viewer.CoverageLabel == "Покрытие" && ReferenceEquals(savedPlacement, viewer.SpatialPlacement),
     "switching to top view retains the calculated scene");
 var projectedRadar = (Geometry)overlayField.GetValue(viewer)!;
 var map = savedPlacement.Result.Coverage;
 Check(viewer.ShadowHeightLimit == map.SampledUpperElevation - map.LowerElevation, "the common shadow slice spans the computed height");
 int index = map.CoveredIndices(0).First();
 var center = map.GetCellCenter(index % map.Columns, index / map.Columns % map.Rows, index / (map.Columns * map.Rows));
 Check(projectedRadar.FillContains(new Point(center.X, center.Y)), "covered spatial cells appear over their XY coordinates");
 await Capture(main, "main-with-spatial-top-view.png");
 viewer.Show3D = true;
 Check(viewer.Is3DActive && ReferenceEquals(savedPlacement, viewer.SpatialPlacement),
     "switching back restores the same 3D result");
 radarSelector.SelectedIndex = 0;
 await Wait(() => viewer.SelectedRadarIndex == 0 && viewer.HasVolumetricShadows == hasBlindZones, "combined radar shadow mesh");
 viewer.RotateView(55, 12);
 viewer.ZoomIn();
 viewer.ZoomIn();
 await Capture(main, "main-with-radio-shadows.png");
 viewer.ShowCoverageVolume = false;
 viewer.HeightScaleIndex = 2;
 viewer.FitScene();
 viewer.RotateView(30, -10);
 viewer.ZoomIn();
 viewer.ZoomIn();
 Check(viewer.HasVolumetricShadows == hasBlindZones && !viewer.ShowShadowSlice, "the common shadow layer is independent of the slice and coverage dome");
 await Capture(main, "main-with-volumetric-shadows.png");
 viewer.ShowShadowSlice = true;
 viewer.ShadowHeight = 24;
 await Task.Delay(60);
 Check(main.GetVisualDescendants().OfType<Slider>().Any(slider => slider.Value == 24),
     "the shadow slice slider tracks elevation changes");
 var selectedScene = vm.SelectedScene;
 vm.SelectedScene = vm.Scenes[1];
 Check(viewer.SpatialPlacement is null && !viewer.HasVolumetricShadows, "an unsolved scene never inherits the preceding shadows");
 vm.SelectedScene = selectedScene;
 await Wait(() => viewer.HasVolumetricShadows == hasBlindZones, "returning to the solved scene restores its shadow geometry");
 await Capture(main, "slice.png");
}
async Task Capture(Window window,string name)
{
 if(window.Content is Panel panel)panel.Background=window.Background;
 await Task.Delay(70);
 using var bitmap=new RenderTargetBitmap(new PixelSize((int)window.ClientSize.Width,(int)window.ClientSize.Height),new Vector(96,96));
 bitmap.Render((Visual)window.Content!);bitmap.Save(Path.Combine(artifacts,name),PngBitmapEncoderOptions.Default);
}
sealed class NamedPicker(string path) : IOutputFolderPicker, IExportFilePicker
{
 public string Path { get; set; } = path;
 public Task<string?> PickJsonAsync(string name) => Task.FromResult<string?>(Path);
 public Task<string?> PickFolderAsync() => throw new Exception("Unexpected folder picker");
}
sealed class Folder(string path):IOutputFolderPicker{public Task<string?> PickFolderAsync()=>Task.FromResult<string?>(path);}
static class NativeWindow
{
    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    internal static extern int GetWindowLong(IntPtr window, int index);
}
sealed class Confirm:IConfirmationService{public Task<bool> ConfirmAsync(string title,string message)=>Task.FromResult(true);}
sealed class Settings : ISettingsFilePicker, ISceneFilesPicker
{
 public Task<string?> PickOpenFileAsync() => Task.FromResult<string?>(null);
 public Task<string?> PickSaveFileAsync() => Task.FromResult<string?>(null);
 public Task<IReadOnlyList<string>> PickSceneFilesAsync() => Task.FromResult<IReadOnlyList<string>>([]);
}
sealed class SlowProvider:IOsmDataProvider
{
 public async Task<OsmData> LoadAsync(OsmImportOptions options,CancellationToken token=default)
 {
  await Task.Delay(90,token);
  string path=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../../docs/examples/territory-demo.osm-project.json"));
  var project=OsmImportProject.TryRead(await File.ReadAllTextAsync(path,token))!;
  return new(project.RawOverpassJson,"synthetic native fixture",DateTimeOffset.UtcNow);
 }
}
sealed class Dialog(Window owner,string folder):IOsmImportDialog
{
 public OsmImportWindow? Window{get;private set;}public OsmImportViewModel? Model{get;private set;}
 public async Task<ISceneSource?> ShowAsync()
 {
  var window=new OsmImportWindow(owner);Window=window;
  var model=new OsmImportViewModel(new SlowProvider(),()=>Task.FromResult<string?>(Path.Combine(folder,"review.osm-project.json")),()=>Task.FromResult<string?>(Path.Combine(folder,"review.osm-project.json"))){Latitude=0,Longitude=0};
  Model=model;window.DataContext=model;model.SceneReady+=source=>window.Close(source);
  return await window.ShowDialog<ISceneSource?>(owner);
 }
}

sealed class ReadyDialog(ISceneSource source):IOsmImportDialog
{
 public Task<ISceneSource?> ShowAsync()=>Task.FromResult<ISceneSource?>(source);
}
