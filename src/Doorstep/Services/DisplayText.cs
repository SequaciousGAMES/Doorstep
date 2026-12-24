namespace Doorstep.Services;

internal static class DisplayText
{
    /// <summary>Puts text on one line and cuts it to a length, without splitting a character pair such as an emoji.</summary>
    public static string SingleLine(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "";

        var text = value.ReplaceLineEndings(" ").Trim();
        if (text.Length <= maxLength)
            return text;

        var end = char.IsHighSurrogate(text[maxLength - 1]) ? maxLength - 1 : maxLength;
        return text[..end];
    }
}
