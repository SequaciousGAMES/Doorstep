using System.Windows;
using Doorstep.Services;

namespace Doorstep.Tests;

public class WindowTests
{
    private static readonly Size DefaultSize = new(1200, 800);
    private static readonly Rect WorkArea = new(0, 0, 1920, 1040);
    private static readonly Rect AllScreens = new(-1920, 0, 3840, 1080);

    [Theory]
    [InlineData(100, 50)]
    [InlineData(-1800, 100)]
    public void A_window_returns_to_where_it_was(double left, double top)
    {
        var saved = new Rect(left, top, 1000, 700);
        Assert.Equal(saved, WindowPlacement.Restore(saved, DefaultSize, WorkArea, AllScreens));
    }

    [Fact]
    public void A_window_is_centered_when_its_place_is_unknown_or_gone()
    {
        var centered = new Rect(360, 120, 1200, 800);

        Assert.Equal(centered, WindowPlacement.Restore(Rect.Empty, DefaultSize, WorkArea, AllScreens));
        Assert.Equal(
            centered,
            WindowPlacement.Restore(new Rect(5000, 100, 1000, 700), DefaultSize, WorkArea, AllScreens));
    }

    [Theory]
    [InlineData("dark", "Dark")]
    [InlineData("Light\r\n", "Light")]
    [InlineData("", "System")]
    [InlineData("99", "System")]
    [InlineData("purple", "System")]
    public void A_saved_appearance_is_read_back(string text, string expected) =>
        Assert.Equal(expected, AppearanceSettings.ParseMode(text).ToString());
}
