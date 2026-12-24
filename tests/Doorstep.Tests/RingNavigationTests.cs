using Doorstep.Services;
using Microsoft.Web.WebView2.Core;

namespace Doorstep.Tests;

public class RingNavigationTests
{
    [Theory]
    [InlineData("https://account.ring.com/account/dashboard", true)]
    [InlineData("https://RING.com/", true)]
    [InlineData("about:blank", true)]
    [InlineData("https://ring.com.evil.example/", false)]
    [InlineData("https://notring.com/", false)]
    [InlineData("https://ring.com@evil.example/", false)]
    [InlineData("file://ring.com/share", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Only_ring_pages_stay_in_the_window(string? uri, bool allowed) =>
        Assert.Equal(allowed, RingNavigation.IsAllowed(uri));

    [Theory]
    [InlineData("https://account.ring.com/account/dashboard", true)]
    [InlineData("https://ring.com/?next=account.ring.com", false)]
    [InlineData("", false)]
    public void The_account_site_is_known_by_its_host(string uri, bool expected) =>
        Assert.Equal(expected, RingNavigation.IsAccountSite(uri));

    [Theory]
    [InlineData("https://account.ring.com/login?code=secret", "https://account.ring.com/login")]
    [InlineData("https://example.com/path?q=secret", "example.com")]
    [InlineData("about:blank", "about")]
    public void Logged_addresses_leave_out_details(string uri, string expected) =>
        Assert.Equal(expected, RingNavigation.Describe(uri));

    [Theory]
    [InlineData(CoreWebView2WebErrorStatus.HostNameNotResolved, true)]
    [InlineData(CoreWebView2WebErrorStatus.Disconnected, true)]
    [InlineData(CoreWebView2WebErrorStatus.CertificateIsInvalid, false)]
    public void Only_connection_problems_are_retried(CoreWebView2WebErrorStatus status, bool retried) =>
        Assert.Equal(retried, RingNavigation.IsConnectionProblem(status));

    [Fact]
    public void Retries_slow_down_to_the_limit_and_start_over_after_success()
    {
        var backoff = new RetryBackoff(TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(50));

        Assert.Equal([15, 30, 50, 50], Enumerable.Range(0, 4).Select(_ => backoff.Next().TotalSeconds));
        backoff.Reset();
        Assert.Equal(15, backoff.Next().TotalSeconds);
    }
}
