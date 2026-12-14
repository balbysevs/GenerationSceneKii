using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using SceneGenerator.Desktop.ViewModels;

namespace SceneGenerator.Desktop.Views;

public partial class OsmImportWindow : Window
{
    public OsmImportWindow() => AvaloniaXamlLoader.Load(this);

    protected override void OnClosed(System.EventArgs e)
    {
        if (DataContext is OsmImportViewModel model) model.Cancel();
        base.OnClosed(e);
    }
}
