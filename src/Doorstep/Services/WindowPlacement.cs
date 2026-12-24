using System.Windows;

namespace Doorstep.Services;

internal static class WindowPlacement
{
    private const double MinVisibleWidth = 100;
    private const double MinVisibleHeight = 50;

    /// <summary>Shrinks a new window to the screen, so that its title bar can be reached.</summary>
    public static void FitToScreen(Window window)
    {
        window.Width = Math.Min(window.Width, SystemParameters.WorkArea.Width);
        window.Height = Math.Min(window.Height, SystemParameters.WorkArea.Height);
    }

    /// <summary>
    /// Returns the saved bounds while enough of them is still on a screen. Otherwise
    /// (nothing saved, or that monitor is gone) centers the default size.
    /// </summary>
    public static Rect Restore(Rect saved, Size defaultSize, Rect workArea, Rect allScreens)
    {
        if (!saved.IsEmpty)
        {
            var visible = Rect.Intersect(saved, allScreens);
            if (!visible.IsEmpty && visible.Width >= MinVisibleWidth && visible.Height >= MinVisibleHeight)
                return saved;
        }

        return new Rect(
            workArea.Left + ((workArea.Width - defaultSize.Width) / 2),
            workArea.Top + ((workArea.Height - defaultSize.Height) / 2),
            defaultSize.Width,
            defaultSize.Height);
    }
}
