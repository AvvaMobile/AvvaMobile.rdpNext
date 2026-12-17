namespace RdpNext.Vpn.Tests;

public class VpnServiceTests
{
    private const string Address = "vpn.example.com:443";
    private readonly Fake _fake = new();
    private readonly VpnService _service;

    public VpnServiceTests() => _service = new VpnService(_fake, _fake);

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SameAddressSignsInOnce()
    {
        var both = await Task.WhenAll(_service.AcquireAsync(Address, null, Cancel), _service.AcquireAsync(Address, null, Cancel));

        Assert.Equal(1, _fake.SignIns);
        both[0]!.Dispose();
        both[0]!.Dispose();
        Assert.True(both[1]!.IsAlive);
        both[1]!.Dispose();
        Assert.False(_fake.Tunnels.Single().IsAlive);
    }

    [Fact]
    public async Task DeadVpnIsOpenedAgain()
    {
        await _service.AcquireAsync(Address, null, Cancel);
        _fake.Tunnels[0].IsAlive = false;

        var lease = await _service.AcquireAsync(Address, null, Cancel);

        Assert.True(lease!.IsAlive);
        Assert.Equal(2, _fake.SignIns);
    }

    [Fact]
    public async Task CancelledSignInAsksAgainNextTime()
    {
        _fake.Id = null;
        Assert.Null(await _service.AcquireAsync(Address, null, Cancel));

        _fake.Id = "1";
        Assert.NotNull(await _service.AcquireAsync(Address, null, Cancel));
    }

    [Fact]
    public async Task FailureIsReportedAndRetried()
    {
        _fake.Failure = new VpnException(VpnError.SignInRejected);
        Assert.Equal(VpnError.SignInRejected,
            (await Assert.ThrowsAsync<VpnException>(() => _service.AcquireAsync(Address, null, Cancel))).Error);

        _fake.Failure = null;
        Assert.NotNull(await _service.AcquireAsync(Address, null, Cancel));
    }

    // Tek bekleyen sekme kapanırsa giriş penceresi de kapanır.
    [Fact]
    public async Task LastWaiterLeavingCancelsSignIn()
    {
        _fake.Wait = true;
        using var leave = new CancellationTokenSource();
        var waiting = _service.AcquireAsync(Address, null, leave.Token);

        leave.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
        await _fake.Cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5), Cancel);
    }

    // Parolayla girişte web sayfası açılmaz; başka kullanıcı ayrı VPN açar.
    [Fact]
    public async Task PasswordSkipsWebSignIn()
    {
        await _service.AcquireAsync(Address, new VpnCredentials("ali", "pw"), Cancel);
        await _service.AcquireAsync(Address, new VpnCredentials("ali", "pw"), Cancel);
        await _service.AcquireAsync(Address, new VpnCredentials("veli", "pw"), Cancel);

        Assert.Equal(0, _fake.SignIns);
        Assert.Equal(["ali", "veli"], _fake.Users);
    }

    private sealed class Tunnel : IVpnTunnel
    {
        public int ProxyPort => 1080;

        public bool IsAlive { get; set; } = true;

        public void Dispose() => IsAlive = false;
    }

    private sealed class Fake : IVpnConnector, IVpnSignIn
    {
        public string? Id { get; set; } = "1";

        public Exception? Failure { get; set; }

        public bool Wait { get; set; }

        public int SignIns { get; private set; }

        public List<Tunnel> Tunnels { get; } = [];

        public TaskCompletionSource Cancelled { get; } = new();

        public async Task<string?> SignInAsync(string address, VpnCredentials? prefill, CancellationToken cancel)
        {
            SignIns++;
            if (!Wait)
                return Id;
            await using var _ = cancel.Register(() => Cancelled.TrySetResult());
            await Cancelled.Task;
            return null;
        }

        public List<string> Users { get; } = [];

        public Task<IVpnTunnel> ConnectAsync(string address, VpnCredentials credentials, CancellationToken cancel)
        {
            Users.Add(credentials.Username);
            return ConnectAsync(address, "", cancel);
        }

        public Task<IVpnTunnel> ConnectAsync(string address, string signInId, CancellationToken cancel)
        {
            if (Failure is not null)
                throw Failure;
            Tunnels.Add(new Tunnel());
            return Task.FromResult<IVpnTunnel>(Tunnels[^1]);
        }
    }
}
