namespace RdpNext.Vpn.Tests;

// openconnect yerine küçük bir kabuk betiği çalışır; gerçek VPN'e bağlanmaz.
public sealed class OpenConnectTunnelTests : IDisposable
{
    // Yolda boşluk ve tırnak olsa da ocproxy bulunmalı.
    private readonly string _dir = Directory.CreateDirectory(
        Path.Combine(Path.GetTempPath(), "rdpnext vpn's " + Guid.NewGuid())).FullName;

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private VpnTools Tools(string openconnect, string ocproxy = "exit 0") => new(Script("openconnect", openconnect), Script("ocproxy", ocproxy));

    private string Script(string name, string body)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllText(path, "#!/bin/sh\n" + body + "\n");
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return path;
    }

    private string At(string name) => Path.Combine(_dir, name);

    [Fact]
    public async Task OpensProxyAndLogsOutOnDispose()
    {
        Assert.SkipUnless(OperatingSystem.IsMacOS(), "Yalnız Mac.");
        // $0'ın klasörü çalışma alanı; --script değeri sondan bir önceki argümandır.
        var tools = Tools(
            """
            dir=$(dirname "$0"); echo "$@" > "$dir/args"; read cookie; echo "$cookie" > "$dir/cookie"
            while [ "$1" != "--script" ]; do shift; done
            sh -c "exec $2" & child=$!
            trap 'kill $child; echo out > "$dir/logout"; exit 0' INT
            while :; do sleep 0.1; done
            """,
            "exec /usr/bin/nc -lk 127.0.0.1 \"$2\"");

        var tunnel = await OpenConnectTunnel.StartAsync(tools, "vpn.example.com:443", "SVPNCOOKIE=gizli", "pin-sha256:x", Cancel);

        Assert.True(tunnel.IsAlive);
        Assert.Equal("SVPNCOOKIE=gizli\n", File.ReadAllText(At("cookie")));
        Assert.DoesNotContain("gizli", File.ReadAllText(At("args")));
        tunnel.Dispose();
        Assert.False(tunnel.IsAlive);
        for (var i = 0; i < 50 && !File.Exists(At("logout")); i++)
            await Task.Delay(100, Cancel);
        Assert.True(File.Exists(At("logout")));
    }

    [Fact]
    public async Task FailureCarriesLastMessage()
    {
        Assert.SkipUnless(OperatingSystem.IsMacOS(), "Yalnız Mac.");
        var tools = Tools("read cookie; echo 'Cookie was rejected' >&2; echo 'Server says no' >&2; sleep 0.3; exit 1");

        var e = await Assert.ThrowsAsync<VpnException>(() =>
            OpenConnectTunnel.StartAsync(tools, "vpn.example.com:443", "SVPNCOOKIE=x", "pin-sha256:x", Cancel));

        Assert.Equal(VpnError.ConnectFailed, e.Error);
        Assert.Equal("Server says no", e.Detail);
    }

    public void Dispose() => Directory.Delete(_dir, recursive: true);
}
