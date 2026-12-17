using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using SceneGenerator.Desktop.Controls;
using SceneGenerator.Desktop.ViewModels;

namespace SceneGenerator.Desktop.Views;

public partial class OsmImportWindow : Window
{
    private readonly OsmBuildingsPreview _preview;

    public OsmImportWindow() : this(null) { }

    public OsmImportWindow(Window? owner)
    {
        AvaloniaXamlLoader.Load(this);
        WindowSizing.FitToScreen(this, owner);
        _preview = this.FindControl<OsmBuildingsPreview>("Preview")!;
        _preview.BuildingPicked += SelectOnMap;
    }

    private void SelectOnMap(OsmBuildingItemViewModel? item)
    {
        if (DataContext is not OsmImportViewModel model) return;
        model.SelectOnMap(item);
        if (item is not null) this.FindControl<ListBox>("BuildingList")!.ScrollIntoView(item);
    }

    private void OnClose(object? sender, RoutedEventArgs e) => Close();
    private void OnZoomIn(object? sender, RoutedEventArgs e) => _preview.ZoomIn();
    private void OnZoomOut(object? sender, RoutedEventArgs e) => _preview.ZoomOut();
    private void OnFit(object? sender, RoutedEventArgs e) => _preview.FitScene();
    private void OnFocusBuilding(object? sender, RoutedEventArgs e) => _preview.FocusSelected();

    protected override void OnClosed(System.EventArgs e)
    {
        if (DataContext is OsmImportViewModel model) model.Cancel();
        base.OnClosed(e);
    }
}
