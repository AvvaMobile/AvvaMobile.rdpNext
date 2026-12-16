namespace RdpNext.Vpn;

public enum VpnError
{
    // openconnect ya da ocproxy bu bilgisayarda yok.
    ToolsMissing,
    // VPN sunucusunun sertifikası doğrulanamadı.
    UntrustedCertificate,
    // Giriş yapıldı ama VPN oturumu verilmedi.
    SignInRejected,
    ConnectFailed,
}

public sealed class VpnException(VpnError error, string? detail = null) : Exception(detail ?? error.ToString())
{
    public VpnError Error { get; } = error;

    public string? Detail { get; } = detail;
}

// Açık bir VPN. Bilgisayarın ağ ayarına dokunmaz; yalnız ProxyPort'taki yerel SOCKS5'ten geçen bağlantılar VPN'e girer.
public interface IVpnTunnel : IDisposable
{
    int ProxyPort { get; }

    bool IsAlive { get; }
}

public interface IVpnConnector
{
    // signInId: web girişinin sonunda 127.0.0.1:8020'ye dönen tek kullanımlık kimlik.
    Task<IVpnTunnel> ConnectAsync(string address, string signInId, CancellationToken cancel);
}

// Web giriş penceresi; kullanıcı vazgeçerse null.
public interface IVpnSignIn
{
    Task<string?> SignInAsync(string address, CancellationToken cancel);
}
