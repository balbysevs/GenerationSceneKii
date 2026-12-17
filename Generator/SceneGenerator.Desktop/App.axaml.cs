using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using RadarPlacement.Core;
using SceneGenerator.Desktop.Services;
using SceneGenerator.Desktop.ViewModels;
using SceneGenerator.Desktop.Views;

namespace SceneGenerator.Desktop;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new MainWindow();
            window.DataContext = new MainViewModel(
                new StorageOutputFolderPicker(window),
                new WindowConfirmationService(window),
                new StorageSettingsFilePicker(window),
                new WindowOsmImportDialog(window),
                new ScenePlacementService(new RadarPlacementSolver2D(), new RadarPlacementSolver3D()),
                new StorageSettingsFilePicker(window, solverSettings: true));
            desktop.MainWindow = window;
            if (System.Reflection.Assembly.GetEntryAssembly() == typeof(App).Assembly &&
                window.DataContext is MainViewModel model)
            {
                window.Opened += async (_, _) => await model.StartSessionAsync(MainViewModel.DataFolder);
                window.Closed += (_, _) =>
                {
                    try { model.FlushSessionAsync().GetAwaiter().GetResult(); }
                    catch (System.Exception ex) { System.Diagnostics.Trace.TraceError(ex.Message); }
                };
            }
        }

        base.OnFrameworkInitializationCompleted();
    }
}
