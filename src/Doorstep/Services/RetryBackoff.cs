namespace Doorstep.Services;

/// <summary>Waiting times that double from the first delay up to a limit.</summary>
internal sealed class RetryBackoff(TimeSpan first, TimeSpan limit)
{
    private readonly TimeSpan _first = first;
    private TimeSpan _next = first;

    public TimeSpan Next()
    {
        var delay = _next;
        _next = delay * 2 < limit ? delay * 2 : limit;
        return delay;
    }

    public void Reset() => _next = _first;
}
