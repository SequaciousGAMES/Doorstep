using Doorstep.Services;
using Microsoft.Toolkit.Uwp.Notifications;

namespace Doorstep.Tests;

public class ToastArgumentTests
{
    [Theory]
    [InlineData("web:motion")]
    [InlineData("web:a&b=c;d%20e")]
    public void An_id_survives_the_trip_through_a_notification(string id)
    {
        var sent = new ToastArguments { { ToastService.IdArgument, id }, ToastService.InstallArgument };
        var received = ToastArguments.Parse(sent.ToString());

        Assert.Equal(id, received[ToastService.IdArgument]);
        Assert.True(received.Contains(ToastService.InstallArgument));
    }

    [Fact]
    public void Empty_arguments_hold_nothing()
    {
        Assert.Empty(ToastArguments.Parse(null));
        Assert.Empty(ToastArguments.Parse(""));
    }
}
