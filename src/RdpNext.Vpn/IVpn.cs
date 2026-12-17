namespace RdpNext.Vpn;

public sealed class VpnCredentials(string username, string password)
{
    public string Username { get; } = username;

    public string Password { get; } = password;
}

public enum VpnError
{
    // openconnect ya da ocproxy bu bilgisayarda yok.
    ToolsMissing,
    // Parolayla girişte kullanıcı adı ya da parola kayıtlı değil.
    CredentialsMissing,
    // VPN sunucusunun sertifikası doğrulanamadı.
    UntrustedCertificate,
    // Giriş kabul edilmedi ya da VPN oturumu verilmedi.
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

    Task<IVpnTunnel> ConnectAsync(string address, VpnCredentials credentials, CancellationToken cancel);
}

// Web giriş penceresi; kullanıcı vazgeçerse null. prefill sayfadaki kutulara yazılır, göndermeyi kullanıcı yapar.
public interface IVpnSignIn
{
    Task<string?> SignInAsync(string address, VpnCredentials? prefill, CancellationToken cancel);
}
