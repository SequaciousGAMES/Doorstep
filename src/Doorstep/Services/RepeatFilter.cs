namespace Doorstep.Services;

/// <summary>Recognizes an alert whose text was already shown within a short window.</summary>
internal sealed class RepeatFilter(TimeSpan window)
{
    private readonly Dictionary<(string Title, string Body), DateTimeOffset> _shown = [];

    public bool IsRepeat(string title, string body, DateTimeOffset now)
    {
        foreach (var (alert, shownAt) in _shown)
        {
            if (now - shownAt >= window)
                _shown.Remove(alert);
        }

        return !_shown.TryAdd((title, body), now);
    }
}
