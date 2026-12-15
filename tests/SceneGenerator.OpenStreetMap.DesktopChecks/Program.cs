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
using RadarPlacement.Core.Spatial;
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
  if (args.Contains("--osm-scenes")) await CheckOsmScenes(null);
  await RunViewModelChecks();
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
   if (args.Contains("--osm-scenes")) await CheckOsmScenes((MainWindow)desktop.MainWindow!);
   else await Run(desktop);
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

async Task CheckOsmScenes(MainWindow? window)
{
 var paths = args.Where(a => a.EndsWith(".json", StringComparison.OrdinalIgnoreCase)).ToArray();
 Check(paths.Length > 0, "pass scene JSON paths after --osm-scenes");
 var vm = new MainViewModel(new Folder(temp), new Confirm(), new Settings(paths));
 if (window is not null)
 {
  window.DataContext = vm;
  window.GetVisualDescendants().OfType<TabControl>().Single().SelectedIndex = 1;
  await Wait(() => window.GetVisualDescendants().OfType<ScenePlacementPanel>().Any(), "solver panel");
 }
 await vm.OpenSceneFilesCommand.ExecuteAsync(null);
 Check(vm.Scenes.Count == paths.Length, vm.ErrorMessage);
 var solver = vm.RadarPlacement;
 solver.RadarCount = 2;
 for (int i = 0; i < paths.Length; i++)
 {
  var scene = vm.Scenes[i];
  vm.SelectedScene = scene;
  Check(solver.CalculateCommand.CanExecute(null), solver.SceneAvailability);
  await solver.CalculateCommand.ExecuteAsync(null);
  Check(solver.HasResult && !solver.HasError, solver.Error);
  if (solver.SpatialPlacement is { } spatial)
  {
   Check(spatial.Result.Radars.Count == 2, "expected two radars");
   foreach (var radar in spatial.Result.Radars)
   {
    var roof = scene.KiiObjects.Single(o => o.Id == radar.ObjectId).Geometry;
    Check(roof.Footprint.Contains(new(radar.Position.X, radar.Position.Y)) &&
       Math.Abs(roof.BaseElevation + roof.Height + radar.TowerHeight - radar.Position.Z) < 1e-8, "invalid roof");
   }
  }
  if (window is null) continue;
  var viewport = window.FindControl<SceneView>("SceneViewport")!;
  await Wait(() => ReferenceEquals(viewport.SpatialPlacement ?? (ScenePlacement?)viewport.Placement, solver.Placement),
      "selected placement reaches viewport");
  await Capture(window, $"osm-solved-{i}.png");
 }
}

async Task RunViewModelChecks()
{
 string example = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../docs/examples/territory-demo.osm-project.json"));
 var model = new OsmImportViewModel(new SlowProvider(), () => Task.FromResult<string?>(example));
 ISceneSource? result = null;
 int delivered = 0;
 model.SceneReady += source => { result = source; delivered++; };
 await model.OpenFileCommand.ExecuteAsync(null);
 Check(model.Buildings.Count == 4 && model.SelectedBuilding?.Id == "way/1", "demo opens with its saved KII");
 Check(model.CreateSceneCommand.CanExecute(null), "demo can be used immediately after opening");
 Check(model.QualityText.Contains("Предупреждений: 1"), "quality warnings remain visible before import");
 await model.CreateSceneCommand.ExecuteAsync(null);
 Check(delivered == 1 && result is not null && model.ErrorMessage == "", "using demo delivers a scene without an extra acknowledgement");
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
 var multi = new MainViewModel(new Folder(temp), new Confirm(), new Settings(), new ReadyDialog(result));
 await multi.ImportOsmCommand.ExecuteAsync(null);
 Check(multi.RadarPlacement.CalculateCommand.CanExecute(null), "multiple OSM roofs enable calculation");
 await multi.RadarPlacement.CalculateCommand.ExecuteAsync(null);
 var solvedOsm = multi.RadarPlacement.SpatialPlacement ?? throw new Exception(multi.RadarPlacement.Error);
 Check(solvedOsm.Result.Scene.Roofs.Count == 2 && solvedOsm.Result.Radars.All(r =>
     solvedOsm.Result.Scene.Roofs.Any(b => b.Footprint.ObjectId == r.ObjectId &&
         b.Footprint.Contains(new(r.Position.X, r.Position.Y)) && b.Roof + r.TowerHeight == r.Position.Z)),
     "OSM placements use the selected roof and its elevation");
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

async Task Run(IClassicDesktopStyleApplicationLifetime desktop)
{
 var main=(MainWindow)desktop.MainWindow!;await Task.Delay(150);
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
 await model.LoadOnlineCommand.ExecuteAsync(null);
 Check(model.Buildings.Count==4&&model.SelectedBuilding is null,"four imported buildings and explicit KII selection");
 Check(model.QualityText.Contains("по умолчанию: 1"),"height quality shown");
 var preview=window.GetLogicalDescendants().OfType<OsmBuildingsPreview>().Single();
 Check(ReferenceEquals(preview.Buildings,model.Buildings)&&preview.AreaLength==1000,"preview bindings");
 var list=window.GetLogicalDescendants().OfType<ListBox>().Single();
 list.SelectedIndex=model.Buildings.ToList().FindIndex(b=>b.Id=="way/1");await Task.Delay(80);
 Check(model.SelectedBuilding?.Id=="way/1"&&preview.SelectedBuilding?.Id=="way/1","list selection synchronizes preview and KII");
 var target=model.Buildings.Single(b=>b.Id=="way/2");
 var centre=target.Building.Footprint.GetCenterPoint();
 double scale=Math.Min((preview.Bounds.Width-40)/preview.AreaLength,(preview.Bounds.Height-55)/preview.AreaWidth);
 var click=new Point((preview.Bounds.Width-preview.AreaLength*scale)/2+centre.X*scale,30+preview.AreaWidth*scale-centre.Y*scale);
 var pointer=new Avalonia.Input.Pointer(1,PointerType.Mouse,true);
 var input=new PointerPressedEventArgs(preview,pointer,window,preview.TranslatePoint(click,window)!.Value,0,new PointerPointProperties(RawInputModifiers.LeftMouseButton,PointerUpdateKind.LeftButtonPressed),KeyModifiers.None,1);
 typeof(OsmBuildingsPreview).GetMethod("OnPointerPressed",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(preview,[input]);
 await Task.Delay(40);
 Check(model.SelectedBuilding?.Id=="way/2",$"clicking footprint selects KII through binding; vm={model.SelectedBuilding?.Id}; preview={preview.SelectedBuilding?.Id}; input={input.GetPosition(preview)}; click={click}; bounds={preview.Bounds}; centre={centre}; enabled={preview.IsEffectivelyEnabled}");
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
 Check(preview.Bounds.Width>400&&preview.Bounds.Height>50,"preview usable at minimum window size");
 await model.SaveProjectCommand.ExecuteAsync(null);
 Check(File.Exists(Path.Combine(temp,"review.osm-project.json")),"save reviewed project through native window model");
 await model.CreateSceneCommand.ExecuteAsync(null);await task;
 Check(!vm.IsWorkingWithSettings&&vm.Scenes.Count==1,"import replaces series only after success");
 Check(vm.SelectedScene!.Objects[0].Id=="way/1"&&vm.SelectedScene.KiiObjects.Count==2&&vm.SelectedScene.Bounds.Height==75,"chosen KII and manual height transferred");
 var viewer=main.FindControl<SceneView>("SceneViewport")!;await Task.Delay(80);
 Check(ReferenceEquals(viewer.Scene,vm.SelectedScene)&&viewer.Has3DScene,"existing 3D viewer consumes imported Scene");
 viewer.FocusKii();
 Check(vm.SelectedScene.KiiObjects.SelectMany(o=>o.Geometry.GetBasePoints().Concat(o.Geometry.GetRoofPoints())).All(p=>viewer.TryProjectPoint(p,out var screen)&&screen.X>=0&&screen.Y>=0&&screen.X<=viewer.Bounds.Width&&screen.Y<=viewer.Bounds.Height),"focus keeps both KII within viewport");
 await vm.SaveAllCommand.ExecuteAsync(null);
 using(var export=JsonDocument.Parse(File.ReadAllText(Path.Combine(temp,"scene-000001.json"))))
  Check(export.RootElement.GetProperty("source").GetProperty("type").GetString()=="openstreetmap","same exporter emits OSM source");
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
 CheckRadioShadows();
 await Wait(() => !viewer.IsBuildingShadowVolume, "3D shadow mesh computation completes");
 Check(viewer.HasVolumetricShadows, "the viewport displays a 3D shadow mesh");
 await Capture(main, "main-with-spatial-placement.png");
 radarSelector.SelectedIndex = 1;
 await Wait(() => viewer.SelectedRadarIndex == 1 && !viewer.IsBuildingShadowVolume, "selected radar shadow mesh");
 Check(vm.RadarPlacement.SelectedRadarIndex == 1, "selecting a 3D radar updates the view model and viewport");
 await Capture(main, "main-with-single-radar.png");
 radarSelector.SelectedIndex = 0;
 await Wait(() => viewer.SelectedRadarIndex == 0 && !viewer.IsBuildingShadowVolume, "combined radar shadow mesh");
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
 Check(viewer.HasVolumetricShadows && !viewer.ShowShadowSlice, "shadows remain visible as a mesh when the slice and coverage dome are hidden");
 await Capture(main, "main-with-volumetric-shadows.png");
 viewer.ShowShadowSlice = true;
 viewer.ShadowHeight = 24;
 await Task.Delay(60);
 Check(main.GetVisualDescendants().OfType<Slider>().Any(slider => slider.Value == 24),
     "the shadow slice slider tracks elevation changes");
}
void CheckRadioShadows()
{
 var scene = new SpatialScene(new(0, 0, 20, 20), 0, 20,
     new SpatialBuilding(new(1, 3, 4, 11), 0, 2), [new SpatialBuilding(new(6, 9, 8, 11), 0, 6)]);
 var first = new SpatialRadar(new(1, 10, 5), 15, 3);
 var second = new SpatialRadar(new(2, 3, 5), 15, 3);
 var factory = typeof(SceneView).Assembly.GetType("SceneGenerator.Desktop.Controls.Rendering.SpatialRadioShadows")!
     .GetMethod("Create", BindingFlags.Public | BindingFlags.Static)!;
 Geometry? Slice(double height, params SpatialRadar[] radars) => (Geometry?)factory.Invoke(null, [scene, radars, height]);
 var hidden = new Point(12, 10);
 var ground = Slice(0, first);
 Check(ground is not null && ground.FillContains(hidden), "wall casts a continuous shadow beyond its footprint");
 Check(!ground!.FillContains(new Point(18, 10)) && !ground.FillContains(new Point(7, 10)),
     "shadow is clipped to radar range and skips the building interior");
 Check(Slice(8, first)?.FillContains(hidden) != true, "a ray above the wall is visible on the raised slice");
 Check(Slice(0, first, second)?.FillContains(hidden) != true, "a second radar removes a shadow if it sees the same point");
}
async Task Capture(Window window,string name)
{
 if(window.Content is Panel panel)panel.Background=window.Background;
 await Task.Delay(70);
 using var bitmap=new RenderTargetBitmap(new PixelSize((int)window.ClientSize.Width,(int)window.ClientSize.Height),new Vector(96,96));
 bitmap.Render((Visual)window.Content!);bitmap.Save(Path.Combine(artifacts,name),PngBitmapEncoderOptions.Default);
}
sealed class Folder(string path):IOutputFolderPicker{public Task<string?> PickFolderAsync()=>Task.FromResult<string?>(path);}
sealed class Confirm:IConfirmationService{public Task<bool> ConfirmAsync(string title,string message)=>Task.FromResult(true);}
sealed class Settings(params string[] paths) : ISettingsFilePicker, ISceneFilesPicker
{
 public Task<string?> PickOpenFileAsync() => Task.FromResult<string?>(null);
 public Task<string?> PickSaveFileAsync() => Task.FromResult<string?>(null);
 public Task<IReadOnlyList<string>> PickSceneFilesAsync() => Task.FromResult<IReadOnlyList<string>>(paths);
}
sealed class SlowProvider:IOsmDataProvider
{
 public async Task<OsmData> LoadAsync(OsmImportOptions options,CancellationToken token=default)
 {
  await Task.Delay(90,token);
  string path=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../docs/examples/territory-demo.osm-project.json"));
  var project=OsmImportProject.TryRead(await File.ReadAllTextAsync(path,token))!;
  return new(project.RawOverpassJson,"synthetic native fixture",DateTimeOffset.UtcNow);
 }
}
sealed class Dialog(Window owner,string folder):IOsmImportDialog
{
 public OsmImportWindow? Window{get;private set;}public OsmImportViewModel? Model{get;private set;}
 public async Task<ISceneSource?> ShowAsync()
 {
  var window=new OsmImportWindow();Window=window;
  var model=new OsmImportViewModel(new SlowProvider(),()=>Task.FromResult<string?>(Path.Combine(folder,"review.osm-project.json")),()=>Task.FromResult<string?>(Path.Combine(folder,"review.osm-project.json"))){Latitude=0,Longitude=0};
  Model=model;window.DataContext=model;model.SceneReady+=source=>window.Close(source);
  return await window.ShowDialog<ISceneSource?>(owner);
 }
}

sealed class ReadyDialog(ISceneSource source):IOsmImportDialog
{
 public Task<ISceneSource?> ShowAsync()=>Task.FromResult<ISceneSource?>(source);
}
