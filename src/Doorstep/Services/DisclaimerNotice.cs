using System.IO;

namespace Doorstep.Services;

internal static class DisclaimerNotice
{
    private static readonly string FilePath = Path.Combine(StatusLog.Folder, "notice-accepted");

    public static bool IsAcknowledged => File.Exists(FilePath);

    public static void Acknowledge()
    {
        try
        {
            Directory.CreateDirectory(StatusLog.Folder);
            File.WriteAllText(FilePath, "accepted");
        }
        catch (Exception ex)
        {
            // The notice is shown again next time, which is better than not starting.
            StatusLog.Write("notice save failed: " + ex.Message);
        }
    }
}
