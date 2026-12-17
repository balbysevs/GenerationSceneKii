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
        var cursor = this.FindControl<TextBlock>("MapCursor")!;
        var hint = cursor.Text;
        _preview.CursorMoved += point =>
        {
            if (point is { } p && DataContext is OsmImportViewModel { Projector: { } projector })
            {
                var geo = projector.Unproject(p);
                cursor.Text = $"X {p.X:0.#} м   Y {p.Y:0.#} м   ·   {geo.Latitude:F6}°   {geo.Longitude:F6}°";
            }
            else cursor.Text = hint;
        };
        KeyDown += (_, e) =>
        {
            if (e.Key != Avalonia.Input.Key.Escape) return;
            e.Handled = true;
            if (DataContext is OsmImportViewModel { IsBusy: true } model) model.Cancel();
            else Close();
        };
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
