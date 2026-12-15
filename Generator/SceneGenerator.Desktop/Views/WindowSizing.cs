using System;
using Avalonia.Controls;

namespace SceneGenerator.Desktop.Views;

internal static class WindowSizing
{
    /// <summary>Оставляет место для системного заголовка и рамки на мониторе родительского окна.</summary>
    internal static void FitToScreen(Window window, Window? owner = null)
    {
        var screen = owner is null ? window.Screens.Primary :
            owner.Screens.ScreenFromWindow(owner) ?? owner.Screens.Primary;
        if (screen is null) return;
        FitToWorkArea(window, screen.WorkingArea.Width, screen.WorkingArea.Height, screen.Scaling);
    }

    internal static void FitToWorkArea(Window window, int width, int height, double scaling)
    {
        if (scaling <= 0) return;
        double availableWidth = width / scaling - 32;
        double availableHeight = height / scaling - 64;
        if (availableWidth <= 0 || availableHeight <= 0) return;
        window.MinWidth = Math.Min(window.MinWidth, availableWidth);
        window.MinHeight = Math.Min(window.MinHeight, availableHeight);
        window.Width = Math.Min(window.Width, availableWidth);
        window.Height = Math.Min(window.Height, availableHeight);
    }
}
