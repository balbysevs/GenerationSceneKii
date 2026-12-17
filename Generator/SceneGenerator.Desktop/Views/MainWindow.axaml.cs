using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using SceneGenerator.Desktop.Controls;

namespace SceneGenerator.Desktop.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        AvaloniaXamlLoader.Load(this);
        WindowSizing.FitToScreen(this);
    }

    private void OnClose(object? sender, RoutedEventArgs e) => Close();

    private void OnZoomIn(object? sender, RoutedEventArgs e) =>
        this.FindControl<SceneView>("SceneViewport")?.ZoomIn();

    private void OnZoomOut(object? sender, RoutedEventArgs e) =>
        this.FindControl<SceneView>("SceneViewport")?.ZoomOut();

    private void OnFocusKii(object? sender, RoutedEventArgs e) =>
        this.FindControl<SceneView>("SceneViewport")?.FocusKii();

    private void OnFitScene(object? sender, RoutedEventArgs e) =>
        this.FindControl<SceneView>("SceneViewport")?.FitScene();
}
