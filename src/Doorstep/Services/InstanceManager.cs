using System.Diagnostics;
using System.IO;
using System.IO.Pipes;

namespace Doorstep.Services;

/// <summary>Keeps one copy of Doorstep running for each Windows session, and lets a second launch signal it.</summary>
internal static class InstanceManager
{
    public const string ShowCommand = "show";
    public const string TestToastCommand = "test-toast";

    private static readonly TimeSpan ListenRetryDelay = TimeSpan.FromSeconds(1);
    private static readonly string PipeName = CreatePipeName();
    private static Mutex? _mutex;

    /// <summary>Returns false when another copy is already running.</summary>
    public static bool TryStart(Action<string> onCommand)
    {
        try
        {
            var mutex = new Mutex(initiallyOwned: false, @"Local\Doorstep.SingleInstance", out var created);
            if (!created)
            {
                mutex.Dispose();
                return false;
            }

            _mutex = mutex;
        }
        catch (UnauthorizedAccessException)
        {
            // The running copy was started as administrator.
            return false;
        }

        new Thread(() => Listen(onCommand))
        {
            IsBackground = true,
            Name = "Doorstep.Instance"
        }.Start();
        return true;
    }

    public static void Signal(string command)
    {
        using var client = new NamedPipeClientStream(
            ".", PipeName, PipeDirection.Out, PipeOptions.CurrentUserOnly);
        client.Connect(TimeSpan.FromSeconds(3));
        using var writer = new StreamWriter(client);
        writer.WriteLine(command);
    }

    public static void Release()
    {
        _mutex?.Dispose();
        _mutex = null;
    }

    private static void Listen(Action<string> onCommand)
    {
        while (true)
        {
            try
            {
                using var server = new NamedPipeServerStream(
                    PipeName,
                    PipeDirection.In,
                    maxNumberOfServerInstances: 1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.CurrentUserOnly);
                server.WaitForConnection();
                using var reader = new StreamReader(server);
                var command = reader.ReadLine()?.Trim();
                if (command is ShowCommand or TestToastCommand)
                    onCommand(command);
            }
            catch (Exception ex)
            {
                StatusLog.Write("instance pipe: " + ex.Message);
                Thread.Sleep(ListenRetryDelay);
            }
        }
    }

    // Pipe names are shared by every session on the PC, while the mutex is not. Without
    // the session number, two signed-in people would compete for the same pipe.
    private static string CreatePipeName()
    {
        using var process = Process.GetCurrentProcess();
        return $"Doorstep.Command.{process.SessionId}";
    }
}
