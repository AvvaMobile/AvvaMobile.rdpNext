namespace RdpNext.Vpn;

// Oturumun VPN'deki payı. Bırakılınca, aynı VPN'i kullanan başka oturum yoksa VPN kapanır.
public interface IVpnLease : IDisposable
{
    int ProxyPort { get; }

    bool IsAlive { get; }
}

// Aynı adresi kullanan oturumlar tek VPN'i paylaşır; giriş bir kez sorulur.
public sealed class VpnService(IVpnConnector connector, IVpnSignIn signIn)
{
    private sealed class Shared
    {
        public Task<IVpnTunnel?> Opening { get; set; } = null!;

        public CancellationTokenSource Cancel { get; } = new();

        public int Users { get; set; }
    }

    private readonly object _gate = new();
    private readonly Dictionary<string, Shared> _open = [];

    // Kullanıcı girişten vazgeçerse null. Bağlanılamazsa VpnException.
    public async Task<IVpnLease?> AcquireAsync(string address, CancellationToken cancel)
    {
        Shared shared;
        lock (_gate)
        {
            if (!_open.TryGetValue(address, out shared!) || IsDead(shared))
            {
                shared = new Shared();
                shared.Opening = OpenAsync(address, shared.Cancel.Token);
                _open[address] = shared;
            }
            shared.Users++;
        }
        try
        {
            if (await shared.Opening.WaitAsync(cancel) is { } tunnel)
                return new Lease(tunnel, () => Release(address, shared));
        }
        catch
        {
            Release(address, shared);
            throw;
        }
        Release(address, shared);
        return null;
    }

    private async Task<IVpnTunnel?> OpenAsync(string address, CancellationToken cancel)
    {
        // Giriş penceresi kilit bırakıldıktan sonra açılır.
        await Task.Yield();
        return await signIn.SignInAsync(address, cancel) is { } id ? await connector.ConnectAsync(address, id, cancel) : null;
    }

    private static bool IsDead(Shared shared) =>
        shared.Opening.IsCompleted && (!shared.Opening.IsCompletedSuccessfully || shared.Opening.Result is not { IsAlive: true });

    // Son kullanıcı bırakınca açılmakta olan giriş iptal edilir, açık VPN kapatılır.
    private void Release(string address, Shared shared)
    {
        lock (_gate)
        {
            if (--shared.Users > 0)
                return;
            if (_open.GetValueOrDefault(address) == shared)
                _open.Remove(address);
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
