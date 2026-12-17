namespace RdpNext.Vpn;

// Oturumun VPN'deki payı. Bırakılınca, aynı VPN'i kullanan başka oturum yoksa VPN kapanır.
public interface IVpnLease : IDisposable
{
    int ProxyPort { get; }

    bool IsAlive { get; }
}

// Aynı adresi ve kullanıcıyı kullanan oturumlar tek VPN'i paylaşır; giriş bir kez sorulur.
public sealed class VpnService(IVpnConnector connector, IVpnSignIn signIn)
{
    private sealed class Shared
    {
        public Task<IVpnTunnel?> Opening { get; set; } = null!;

        public CancellationTokenSource Cancel { get; } = new();

        public int Users { get; set; }
    }

    private readonly object _gate = new();
    private readonly Dictionary<(string Address, string? Username), Shared> _open = [];

    // credentials null ise web girişi (SSO) sorulur; kullanıcı vazgeçerse null döner. Bağlanılamazsa VpnException.
    // prefill yalnız web girişinde sayfayı doldurur; VPN paylaşımını etkilemez.
    public async Task<IVpnLease?> AcquireAsync(string address, VpnCredentials? credentials, CancellationToken cancel, VpnCredentials? prefill = null)
    {
        var key = (address, credentials?.Username);
        Shared shared;
        lock (_gate)
        {
            if (!_open.TryGetValue(key, out shared!) || IsDead(shared))
            {
                shared = new Shared();
                shared.Opening = OpenAsync(address, credentials, prefill, shared.Cancel.Token);
                _open[key] = shared;
            }
            shared.Users++;
        }
        try
        {
            if (await shared.Opening.WaitAsync(cancel) is { } tunnel)
                return new Lease(tunnel, () => Release(key, shared));
        }
        catch
        {
            Release(key, shared);
            throw;
        }
        Release(key, shared);
        return null;
    }

    private async Task<IVpnTunnel?> OpenAsync(string address, VpnCredentials? credentials, VpnCredentials? prefill, CancellationToken cancel)
    {
        // Giriş penceresi kilit bırakıldıktan sonra açılır.
        await Task.Yield();
        if (credentials is not null)
            return await connector.ConnectAsync(address, credentials, cancel);
        return await signIn.SignInAsync(address, prefill, cancel) is { } id ? await connector.ConnectAsync(address, id, cancel) : null;
    }

    private static bool IsDead(Shared shared) =>
        shared.Opening.IsCompleted && (!shared.Opening.IsCompletedSuccessfully || shared.Opening.Result is not { IsAlive: true });

    // Son kullanıcı bırakınca açılmakta olan giriş iptal edilir, açık VPN kapatılır.
    private void Release((string Address, string? Username) key, Shared shared)
    {
        lock (_gate)
        {
            if (--shared.Users > 0)
                return;
            if (_open.GetValueOrDefault(key) == shared)
                _open.Remove(key);
        }
        shared.Cancel.Cancel();
        _ = shared.Opening.ContinueWith(t =>
        {
            if (t.IsCompletedSuccessfully)
                t.Result?.Dispose();
            else
                _ = t.Exception;
        }, TaskContinuationOptions.ExecuteSynchronously);
    }

    private sealed class Lease(IVpnTunnel tunnel, Action release) : IVpnLease
    {
        private Action? _release = release;

        public int ProxyPort => tunnel.ProxyPort;

        public bool IsAlive => tunnel.IsAlive;

        public void Dispose() => Interlocked.Exchange(ref _release, null)?.Invoke();
    }
}
