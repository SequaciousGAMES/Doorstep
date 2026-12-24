using System.IO;
using Microsoft.Win32;

namespace Doorstep.Services;

/// <summary>A copy of Doorstep that the setup program installed.</summary>
internal sealed record InstalledCopy(string Folder, bool AllUsers)
{
    // The doubled closing brace is part of the ID that version 1.0.0 was published with.
    // AppId in installer/Doorstep.iss has to stay the same, or an update would install a second copy.
    internal const string UninstallKey =
        @"Software\Microsoft\Windows\CurrentVersion\Uninstall\{8F3C1D6A-2E47-4B90-A5C8-1D7E9B04F6A2}}_is1";

    /// <summary>Finds the copy that is running, or failing that the only one installed.</summary>
    public static InstalledCopy? Find() => Choose(
        Read(RegistryHive.LocalMachine, allUsers: true),
        Read(RegistryHive.CurrentUser, allUsers: false),
        Path.GetDirectoryName(AppIdentity.ExecutablePath));

    internal static InstalledCopy? Choose(InstalledCopy? allUsers, InstalledCopy? currentUser, string? runningFolder)
    {
        if (allUsers != null && IsSameFolder(allUsers.Folder, runningFolder))
            return allUsers;
        if (currentUser != null && IsSameFolder(currentUser.Folder, runningFolder))
            return currentUser;
        if (allUsers != null && currentUser != null)
            return null;

        return allUsers ?? currentUser;
    }

    private static bool IsSameFolder(string left, string? right) =>
        !string.IsNullOrEmpty(right)
        && string.Equals(Normalize(left), Normalize(right), StringComparison.OrdinalIgnoreCase);

    private static string Normalize(string folder) =>
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));

    private static InstalledCopy? Read(RegistryHive hive, bool allUsers)
    {
        try
        {
            using var root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using var key = root.OpenSubKey(UninstallKey);
            var folder = key?.GetValue("Inno Setup: App Path") as string;
            return Directory.Exists(folder) ? new InstalledCopy(Normalize(folder), allUsers) : null;
        }
        catch (Exception ex)
        {
            StatusLog.Write("install lookup failed: " + ex.Message);
            return null;
        }
    }
}
