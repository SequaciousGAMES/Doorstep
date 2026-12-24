using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace Doorstep.Services;

internal enum AppearanceMode
{
    System,
    Light,
    Dark
}

/// <summary>The chosen appearance, and whether it currently means dark. Use this from the UI thread.</summary>
internal static class AppearanceSettings
{
    private static readonly string FilePath = Path.Combine(StatusLog.Folder, "appearance.txt");
    private static bool _systemDark;

    /// <summary>Raised when the appearance switches between light and dark.</summary>
    public static event Action? Changed;

    public static AppearanceMode Mode { get; private set; } = AppearanceMode.System;

    public static bool IsDark => Mode switch
    {
        AppearanceMode.Light => false,
        AppearanceMode.Dark => true,
        _ => _systemDark
    };

    public static void Load()
    {
        _systemDark = ReadSystemDark();
        Mode = ReadMode();
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        LogCurrent();
    }

    public static void Set(AppearanceMode mode)
    {
        if (mode == Mode)
            return;

        try
        {
            Directory.CreateDirectory(StatusLog.Folder);
            File.WriteAllText(FilePath, mode.ToString());
        }
        catch (Exception ex)
        {
            StatusLog.Write("appearance save failed: " + ex.Message);
        }

        Update(() => Mode = mode);
    }

    internal static AppearanceMode ParseMode(string text) =>
        Enum.TryParse<AppearanceMode>(text, ignoreCase: true, out var mode) && Enum.IsDefined(mode)
            ? mode
            : AppearanceMode.System;

    // Changing the appearance reloads the Ring page, so listeners only hear about a
    // change that can be seen. Picking Dark while Windows is already dark is not one.
    private static void Update(Action change)
    {
        var wasDark = IsDark;
        change();
        LogCurrent();
        if (IsDark != wasDark)
            Changed?.Invoke();
    }

    private static void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is not (UserPreferenceCategory.General
            or UserPreferenceCategory.Color
            or UserPreferenceCategory.VisualStyle))
            return;

        // Read even when another mode is chosen, so that System is right when it is picked later.
        var dark = ReadSystemDark();
        Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            if (dark != _systemDark)
                Update(() => _systemDark = dark);
        });
    }

    private static void LogCurrent() =>
        StatusLog.Write($"appearance {Mode} ({(IsDark ? "dark" : "light")})");

    private static AppearanceMode ReadMode()
    {
        try
        {
            if (File.Exists(FilePath))
                return ParseMode(File.ReadAllText(FilePath));
        }
        catch (Exception ex)
        {
            StatusLog.Write("appearance read failed: " + ex.Message);
        }

        return AppearanceMode.System;
    }

    private static bool ReadSystemDark()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is 0;
        }
        catch (Exception ex)
        {
            StatusLog.Write("system theme read failed: " + ex.Message);
            return false;
        }
    }
}
