using System;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using SceneGenerator.Desktop.ViewModels;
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
        AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
    }

    private WindowState? _previousState;
    private void OnKey(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.F11 || (e.Key == Key.Escape && _previousState.HasValue))
        {
            ToggleFullScreen();
            e.Handled = true;
        }
    }

    private void OnFullScreen(object? sender, RoutedEventArgs e) => ToggleFullScreen();

    private void ToggleFullScreen()
    {
        bool expand = _previousState == null;
        var viewer = this.FindControl<Border>("ViewerPane")!;
        foreach (string name in new[] { "SettingsPane", "ScenePane", "HeaderBar" })
            this.FindControl<Control>(name)!.IsVisible = !expand;
        Grid.SetColumn(viewer, expand ? 0 : 1);
        Grid.SetColumnSpan(viewer, expand ? 3 : 1);
        this.FindControl<Button>("FullScreenButton")!.Content = expand ? "Выйти · Esc" : "На весь экран";
        var before = WindowState;
        WindowState = _previousState ?? WindowState.FullScreen;
        _previousState = expand ? before : null;
    }

    private void OnOpenFolder(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel { ExportFolder: { } path } vm) return;
        try
        {
            if (!Directory.Exists(path)) throw new DirectoryNotFoundException("Папка экспорта недоступна.");
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex) { vm.ErrorMessage = ex.Message; }
    }

    private async void OnPng(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm) return;
        if (vm.SelectedScene == null) { vm.ErrorMessage = "Сначала выберите сцену."; return; }
        try
        {
            using var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Сохранить вид сцены", SuggestedFileName = "scene.png", DefaultExtension = "png",
                ShowOverwritePrompt = true, FileTypeChoices = [new FilePickerFileType("PNG") { Patterns = ["*.png"] }]
            });
            if (file == null) return;
            string path = file.TryGetLocalPath() ?? throw new IOException("Выберите локальный файл.");
            var view = this.FindControl<SceneView>("SceneViewport")!;
            MainViewModel.AtomicWrite(path, stream => SavePng(view, stream));
            vm.ExportFolder = Path.GetDirectoryName(path);
            vm.ErrorMessage = "";
            vm.StatusText = $"Вид сохранён в {path}";
        }
        catch (Exception ex) { vm.ErrorMessage = $"Не удалось сохранить PNG. {ex.Message}"; }
    }

    internal static void SavePng(SceneView view, Stream stream)
    {
        var size = view.Bounds.Size;
        if (size.Width < 100 || size.Height < 90) throw new InvalidOperationException("Увеличьте окно просмотра.");
        using var bitmap = new RenderTargetBitmap(PixelSize.FromSize(size, 1), new Vector(96, 96));
        bitmap.Render(view);
        bitmap.Save(stream, PngBitmapEncoderOptions.Default);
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
