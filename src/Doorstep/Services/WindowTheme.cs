using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Doorstep.Services;

/// <summary>Colors a window and its title bar to match the chosen appearance.</summary>
internal static class WindowTheme
{
    private static readonly Color DarkBackground = Color.FromRgb(16, 20, 24);
    private static readonly Color DarkForeground = Color.FromRgb(215, 226, 232);
    private static readonly Color LightBackground = Color.FromRgb(244, 247, 248);
    private static readonly Color LightForeground = Color.FromRgb(26, 36, 40);

    /// <summary>The color behind a page that has not drawn yet.</summary>
    public static System.Drawing.Color PageColor => System.Drawing.Color.FromArgb(
        Background.R, Background.G, Background.B);

    private static Color Background => AppearanceSettings.IsDark ? DarkBackground : LightBackground;

    private static Color Foreground => AppearanceSettings.IsDark ? DarkForeground : LightForeground;

    public static void Apply(Window window)
    {
        window.Background = new SolidColorBrush(Background);
        window.Foreground = new SolidColorBrush(Foreground);

        window.SourceInitialized -= OnSourceInitialized;
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero)
            window.SourceInitialized += OnSourceInitialized;
        else
            NativeMethods.SetTitleBar(
                handle,
                AppearanceSettings.IsDark,
                ToColorRef(Background),
                ToColorRef(Foreground));
    }

    private static void OnSourceInitialized(object? sender, EventArgs e)
    {
        if (sender is Window window)
            Apply(window);
    }

    private static int ToColorRef(Color color) => color.R | (color.G << 8) | (color.B << 16);
}
