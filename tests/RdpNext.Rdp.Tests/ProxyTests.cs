namespace RdpNext.Rdp.Tests;

public class ProxyTests
{
    // VPN'deki sunucuya bağlantı doğrudan değil, yerel SOCKS portundan gider.
    [Theory]
    [InlineData("192.0.2.10")]
    [InlineData("web.corp.example")]
    public async Task ConnectsThroughProxy(string host)
    {
        Assert.SkipUnless(RdpSession.IsAvailable, "C katmanı yok.");
        using var socks = new FakeSocks();
        using var session = new RdpSession();
        var ended = new TaskCompletionSource<RdpEndReason>();
        session.Ended += (reason, _) => ended.TrySetResult(reason);

        session.Start(new RdpConnectOptions(host, 3389, "user", null, "pw", 800, 600, socks.Port));

        var wait = TimeSpan.FromSeconds(15);
        Assert.Equal(host + ":3389", await socks.Requested.WaitAsync(wait, TestContext.Current.CancellationToken));
        Assert.Equal(RdpEndReason.ConnectFailed, await ended.Task.WaitAsync(wait, TestContext.Current.CancellationToken));
    }
}
