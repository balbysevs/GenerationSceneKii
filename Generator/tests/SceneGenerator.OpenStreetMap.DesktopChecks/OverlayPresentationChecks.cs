using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using SceneGenerator.Desktop.Controls;
using SceneGenerator.Desktop.Views;

/// <summary>Exercises the actual XAML bindings with presentation-only state, without a scene or calculation result.</summary>
internal static class OverlayPresentationChecks
{
    internal static async Task RunAsync(MainWindow window, Action<bool, string> check, string artifacts)
    {
        if (!window.IsVisible) window.Show();
        var viewport = window.FindControl<SceneView>("SceneViewport")!;
        var toggle = window.FindControl<CheckBox>("RadioShadowToggle") ??
            window.GetVisualDescendants().OfType<CheckBox>().Single(box =>
                box.GetLogicalText().Contains("Радиотени 3D", StringComparison.Ordinal));
        var hint = window.FindControl<TextBlock>("RadioShadowOverviewHint");

        // Make the existing controls container visible in this artificial state without creating
        // a scene, constructing a result or running any visualization or calculation for it.
        var panel = toggle.GetVisualAncestors().OfType<StackPanel>().First();
        check(!panel.IsEffectivelyVisible, "with no active result, the overlay controls stay hidden");
        panel.SetCurrentValue(Visual.IsVisibleProperty, true);
        check(toggle.IsEffectivelyVisible, "the stub exposes the overlay controls");

        // Read the optional input by registration so the same test can also demonstrate the regression
        // on the former XAML rather than merely failing to compile against it.
        var countProperty = AvaloniaPropertyRegistry.Instance.FindRegistered(viewport, "RadioShadowSourceCount")
            as StyledProperty<int>;
        void SetContext(int sourceCount, int selection)
        {
            if (countProperty is not null) viewport.SetCurrentValue(countProperty, sourceCount);
            viewport.SetCurrentValue(SceneView.SelectedRadarIndexProperty, selection);
        }

        viewport.SetCurrentValue(SceneView.ShowRadioShadowsProperty, true);
        SetContext(1, 0);
        await Task.Delay(50);
        check(toggle.IsEnabled && toggle.IsChecked == true && hint?.IsEffectivelyVisible != true,
            "a one-source overview keeps the existing preference and has no hint");

        SetContext(2, 0);
        await Task.Delay(50);
        Capture(window, Path.Combine(artifacts, "overlay-overview-controls.png"));
        check(!toggle.IsEnabled, "in a multiple-source overview the 3D overlay checkbox is disabled");
        check(toggle.IsChecked == true && viewport.ShowRadioShadows,
            "the restriction does not reset a checked preference");
        check(hint is { IsEffectivelyVisible: true, Text: { } note } &&
                note.Contains("скрыты", StringComparison.OrdinalIgnoreCase) &&
                note.Contains("общем виде", StringComparison.OrdinalIgnoreCase) &&
                note.Contains("нескольких источников", StringComparison.OrdinalIgnoreCase),
            "the visible hint explains the multiple-source overview restriction");
        check(!EffectiveOverlayEnabled(), "the effective display flag is off in a multiple-source overview");

        SetContext(2, 1);
        await Task.Delay(50);
        Capture(window, Path.Combine(artifacts, "overlay-selected-controls.png"));
        check(toggle.IsEnabled && toggle.IsChecked == true && hint?.IsEffectivelyVisible == false &&
                EffectiveOverlayEnabled(),
            "selecting one source restores the checked display option and removes the hint");

        toggle.SetCurrentValue(CheckBox.IsCheckedProperty, false);
        await Task.Delay(50);
        check(!viewport.ShowRadioShadows && !EffectiveOverlayEnabled(),
            "the existing checkbox binding still updates the display preference");
        SetContext(2, -1);
        await Task.Delay(50);
        check(!toggle.IsEnabled && toggle.IsChecked == false && hint?.IsEffectivelyVisible == true,
            "an overview without an explicit selection is restricted without resetting the preference");
        SetContext(2, 2);
        await Task.Delay(50);
        check(toggle.IsEnabled && toggle.IsChecked == false && hint?.IsEffectivelyVisible == false &&
                !EffectiveOverlayEnabled(),
            "a second individually selected source still respects the disabled preference");

        bool EffectiveOverlayEnabled() =>
            typeof(SceneView).GetProperty("RadioShadowOverlayEnabled")?.GetValue(viewport) is true;
    }

    private static string GetLogicalText(this CheckBox box) =>
        box.Content is Panel panel
            ? string.Join(" ", panel.Children.OfType<TextBlock>().Select(text => text.Text))
            : box.Content?.ToString() ?? "";

    private static void Capture(MainWindow window, string name)
    {
        var size = window.ClientSize;
        using var bitmap = new RenderTargetBitmap(new PixelSize((int)size.Width, (int)size.Height), new Vector(96, 96));
        bitmap.Render(window);
        using var output = File.Create(name);
        bitmap.Save(output, PngBitmapEncoderOptions.Default);
    }
}
