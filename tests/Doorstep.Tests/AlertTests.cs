using Doorstep.Services;

namespace Doorstep.Tests;

public class AlertTests
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly RepeatFilter _filter = new(TimeSpan.FromSeconds(20));

    [Fact]
    public void Different_alerts_close_together_are_both_shown()
    {
        Assert.False(_filter.IsRepeat("Front Door", "There is motion", Start));
        Assert.False(_filter.IsRepeat("Front Door", "Someone is at the door", Start.AddSeconds(1)));
    }

    [Fact]
    public void The_same_alert_is_shown_again_only_after_the_window()
    {
        Assert.False(_filter.IsRepeat("Front Door", "There is motion", Start));
        Assert.True(_filter.IsRepeat("Front Door", "There is motion", Start.AddSeconds(19)));
        Assert.False(_filter.IsRepeat("Front Door", "There is motion", Start.AddSeconds(20)));
    }

    [Theory]
    [InlineData("Your password was changed", false)]
    [InlineData("New device authorization request", false)]
    [InlineData("access_token=abc", true)]
    [InlineData("Authorization: Bearer abc", true)]
    public void Only_text_that_holds_a_credential_is_withheld(string text, bool withheld) =>
        Assert.Equal(withheld, AlertDispatcher.ContainsCredential(text));

    [Fact]
    public void Notification_ids_fit_the_windows_limit_and_stay_distinct()
    {
        var shared = new string('a', 100);

        Assert.Equal("web:motion", RingNotifications.CreateId("motion"));
        Assert.Equal(64, RingNotifications.CreateId(shared + "1").Length);
        Assert.NotEqual(RingNotifications.CreateId(shared + "1"), RingNotifications.CreateId(shared + "2"));
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("  one\r\ntwo\nthree ", "one two")]
    [InlineData("abcdef\U0001F514", "abcdef")]
    public void Display_text_is_one_line_of_whole_characters(string? value, string expected) =>
        Assert.Equal(expected, DisplayText.SingleLine(value, 7));
}
