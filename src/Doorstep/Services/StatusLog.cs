using System.Globalization;
using System.IO;

namespace Doorstep.Services;

/// <summary>A small text log. When it is full, it becomes status.old.log and a new one starts.</summary>
internal static class StatusLog
{
    private const long MaxBytes = 200_000;

    /// <summary>The folder for everything that Doorstep keeps for the current user.</summary>
    /// <remarks>Declared first, because the paths below are built from it.</remarks>
    public static string Folder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Doorstep");

    private static readonly Lock Gate = new();
    private static readonly string FilePath = Path.Combine(Folder, "status.log");
    private static readonly string OldFilePath = Path.Combine(Folder, "status.old.log");

    public static void Write(string message)
    {
        var time = DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Folder);
                var file = new FileInfo(FilePath);
                if (file.Exists && file.Length > MaxBytes)
                    file.MoveTo(OldFilePath, overwrite: true);
                File.AppendAllText(FilePath, $"{time} {message}{Environment.NewLine}");
            }
        }
        catch
        {
            // Logging must not take down the app.
        }
    }
}
