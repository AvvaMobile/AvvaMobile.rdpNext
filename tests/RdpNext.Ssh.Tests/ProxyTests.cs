namespace RdpNext.Ssh.Tests;

public class ProxyTests
{
    // VPN'deki sunucuya bağlantı doğrudan değil, yerel SOCKS portundan gider.
    [Theory]
    [InlineData("192.0.2.10")]
    [InlineData("web.corp.example")]
    public async Task ConnectsThroughProxy(string host)
    {
        using var socks = new FakeSocks();
        using var session = new SshSession();
        var ended = new TaskCompletionSource<SshEndReason>();
        session.Ended += (reason, _) => ended.TrySetResult(reason);

        session.Start(new SshConnectOptions(host, 22, "user", "pw", null, null, 80, 24, ProxyPort: socks.Port));

        var wait = TimeSpan.FromSeconds(15);
        Assert.Equal(host + ":22", await socks.Requested.WaitAsync(wait, TestContext.Current.CancellationToken));
        Assert.Equal(SshEndReason.ConnectFailed, await ended.Task.WaitAsync(wait, TestContext.Current.CancellationToken));
    }
}
