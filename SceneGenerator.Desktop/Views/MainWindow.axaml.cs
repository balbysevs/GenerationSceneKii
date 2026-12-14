using System;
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
        var screen = Screens.Primary;
        if (screen is not null)
        {
            double width = screen.WorkingArea.Width / screen.Scaling - 32;
            double height = screen.WorkingArea.Height / screen.Scaling - 64;
            if (width > 0 && height > 0)
            {
                MinWidth = Math.Min(MinWidth, width);
                MinHeight = Math.Min(MinHeight, height);
                Width = Math.Min(Width, width);
                Height = Math.Min(Height, height);
            }
        }
    }

    private void OnZoomIn(object? sender, RoutedEventArgs e) =>
        this.FindControl<SceneView>("SceneViewport")?.ZoomIn();

    private void OnZoomOut(object? sender, RoutedEventArgs e) =>
        this.FindControl<SceneView>("SceneViewport")?.ZoomOut();

    private void OnFocusKii(object? sender, RoutedEventArgs e) =>
        this.FindControl<SceneView>("SceneViewport")?.FocusKii();

    private void OnFitScene(object? sender, RoutedEventArgs e) =>
        this.FindControl<SceneView>("SceneViewport")?.FitScene();
}
