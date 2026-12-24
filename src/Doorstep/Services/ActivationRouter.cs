using System.Windows;

namespace Doorstep.Services;

/// <summary>Hands notification clicks to the window, and keeps one that arrives before the window exists.</summary>
internal static class ActivationRouter
{
    private static readonly Lock Gate = new();
    private static Action<string>? _handler;
    private static string? _pending;

    public static void SetHandler(Action<string> handler)
    {
        string? pending;
        lock (Gate)
        {
            _handler = handler;
            pending = _pending;
            _pending = null;
        }

        if (pending != null)
            Dispatch(handler, pending);
    }

    public static void Enqueue(string arguments)
    {
        Action<string>? handler;
        lock (Gate)
        {
            handler = _handler;
            if (handler == null)
            {
                _pending = arguments;
                return;
            }
        }

        Dispatch(handler, arguments);
    }

    private static void Dispatch(Action<string> handler, string arguments)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null || dispatcher.CheckAccess())
            handler(arguments);
        else
            dispatcher.BeginInvoke(() => handler(arguments));
    }
}
