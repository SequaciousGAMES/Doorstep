using System.Collections.Concurrent;
using Doorstep.Services;

namespace Doorstep.Tests;

public class InstanceTests
{
    [Fact]
    public void A_second_launch_signals_the_first()
    {
        using var received = new BlockingCollection<string>();
        Assert.True(InstanceManager.TryStart(received.Add), "Quit Doorstep before running the tests.");
        try
        {
            foreach (var command in new[] { InstanceManager.ShowCommand, InstanceManager.TestToastCommand })
            {
                InstanceManager.Signal(command);
                Assert.True(received.TryTake(out var arrived, TimeSpan.FromSeconds(5)));
                Assert.Equal(command, arrived);
            }
        }
        finally
        {
            InstanceManager.Release();
        }
    }
}
