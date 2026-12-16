using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace RdpNext.Vpn;

// openconnect süreci; trafiği ocproxy'ye verir, o da 127.0.0.1'de SOCKS5 açar. Yönetici yetkisi gerekmez.
internal sealed partial class OpenConnectTunnel : IVpnTunnel
{
    private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan LogoutWait = TimeSpan.FromSeconds(3);
    private const int SigInt = 2;
    // openconnect 9.21: parola reddedilince ya da ek kod istenince son satır budur.
    private const string SignInFailed = "Failed to complete authentication";

    private readonly Process _process;
    private readonly object _gate = new();
    private string? _lastError;
    private bool _disposed;

    private OpenConnectTunnel(Process process, int port)
    {
        _process = process;
        ProxyPort = port;
    }

    public int ProxyPort { get; }

    public bool IsAlive
    {
        get
        {
            lock (_gate)
                return !_disposed && !_process.HasExited;
        }
    }

    // signIn: giriş yöntemini seçen argümanlar; secret (çerez ya da parola) yalnız standart girdiden verilir.
    public static async Task<IVpnTunnel> StartAsync(VpnTools tools, string address, string pin, string[] signIn, string secret,
        CancellationToken cancel)
    {
        var port = FreePort();
        var info = new ProcessStartInfo(tools.OpenConnect)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var argument in new[]
                 {
                     "--protocol=fortinet", "--servercert", pin, "--non-inter",
                     "--script-tun", "--script", $"{ShellQuote(tools.OcProxy)} -D {port}", "https://" + address,
                 }.Concat(signIn))
            info.ArgumentList.Add(argument);

        Process process;
        try
        {
            process = Process.Start(info)!;
        }
        catch (System.ComponentModel.Win32Exception e)
        {
            throw new VpnException(VpnError.ToolsMissing, e.Message);
        }
        var tunnel = new OpenConnectTunnel(process, port);
        try
        {
            // Çıktı okunmazsa süreç dolu boruda takılır.
            process.OutputDataReceived += (_, _) => { };
            process.ErrorDataReceived += (_, e) => tunnel.Remember(e.Data);
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            await process.StandardInput.WriteLineAsync(secret.AsMemory(), cancel);
            process.StandardInput.Close();
            await tunnel.WaitForProxyAsync(cancel);
            return tunnel;
        }
        catch (Exception e)
        {
            tunnel.Dispose();
            if (e is IOException)
                throw new VpnException(VpnError.ConnectFailed, tunnel._lastError ?? e.Message);
            throw;
        }
    }

    // ocproxy yalnız VPN kurulunca başlar; portu açılınca tünel hazırdır.
    private async Task WaitForProxyAsync(CancellationToken cancel)
    {
        var started = Stopwatch.StartNew();
        while (started.Elapsed < StartTimeout)
        {
            if (_process.HasExited)
            {
                await _process.WaitForExitAsync(cancel);
                throw _lastError == SignInFailed ? new VpnException(VpnError.SignInRejected) : new VpnException(VpnError.ConnectFailed, _lastError);
            }
            if (await CanConnectAsync(cancel))
                return;
            await Task.Delay(200, cancel);
        }
        throw new VpnException(VpnError.ConnectFailed, _lastError);
    }

    private async Task<bool> CanConnectAsync(CancellationToken cancel)
    {
        using var socket = new TcpClient();
        try
        {
            await socket.ConnectAsync(IPAddress.Loopback, ProxyPort, cancel);
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }

    private void Remember(string? line)
    {
        if (!string.IsNullOrWhiteSpace(line) && !line.Contains("COOKIE=", StringComparison.Ordinal)
            && !line.StartsWith("WARNING", StringComparison.Ordinal))
            _lastError = line.Trim();
    }

    private static int FreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    // openconnect --script değerini kabukla çalıştırır.
    internal static string ShellQuote(string path) => "'" + path.Replace("'", "'\\''") + "'";

    // SIGINT ile openconnect VPN'den düzgün çıkar (oturum sunucuda da kapanır). Beklemez; çıkmazsa arkada öldürülür.
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
                return;
            _disposed = true;
        }
        if (!_process.HasExited)
            _ = Kill(_process.Id, SigInt);
        _ = Task.Run(() =>
        {
            if (!_process.WaitForExit(LogoutWait))
                _process.Kill(entireProcessTree: true);
            _process.Dispose();
        });
    }

    [LibraryImport("libc", EntryPoint = "kill")]
    private static partial int Kill(int pid, int signal);
}
