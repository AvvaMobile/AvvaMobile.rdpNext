using System.Net;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace RdpNext.Vpn;

// Web girişinden dönen kimlikle ya da kullanıcı adı ve parolayla tüneli açar. Çerez ve parola diske ve komut satırına yazılmaz.
public sealed class FortiGateConnector(Func<VpnTools?>? tools = null) : IVpnConnector
{
    private const string CookieName = "SVPNCOOKIE";
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(20);

    public async Task<IVpnTunnel> ConnectAsync(string address, string signInId, CancellationToken cancel)
    {
        var found = (tools ?? VpnTools.Find)() ?? throw new VpnException(VpnError.ToolsMissing);
        var (cookie, pin) = await RequestAsync(address, "/remote/saml/auth_id?id=" + Uri.EscapeDataString(signInId), cancel);
        return cookie is null
            ? throw new VpnException(VpnError.SignInRejected)
            : await OpenConnectTunnel.StartAsync(found, address, pin, ["--cookie-on-stdin"], cookie, cancel);
    }

    public async Task<IVpnTunnel> ConnectAsync(string address, VpnCredentials credentials, CancellationToken cancel)
    {
        var found = (tools ?? VpnTools.Find)() ?? throw new VpnException(VpnError.ToolsMissing);
        var (_, pin) = await RequestAsync(address, "/remote/login", cancel);
        return await OpenConnectTunnel.StartAsync(found, address, pin, ["--user", credentials.Username, "--passwd-on-stdin"],
            credentials.Password, cancel);
    }

    // Sunucunun sertifikasını doğrular, anahtarının özetini ve varsa verdiği VPN çerezini döner.
    private static async Task<(string? Cookie, string Pin)> RequestAsync(string address, string path, CancellationToken cancel)
    {
        // Sertifika burada işletim sisteminin güven deposuyla doğrulanır; openconnect yalnız bu anahtarı kabul eder.
        string? pin = null;
        var untrusted = false;
        using var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            SslOptions = new SslClientAuthenticationOptions
            {
                RemoteCertificateValidationCallback = (_, certificate, _, errors) =>
                {
                    untrusted = errors != SslPolicyErrors.None || certificate is null;
                    if (!untrusted)
                        pin = Pin(certificate!);
                    return !untrusted;
                },
            },
        };
        using var http = new HttpClient(handler) { Timeout = RequestTimeout };
        try
        {
            using var response = await http.GetAsync($"https://{address}{path}",
                HttpCompletionOption.ResponseHeadersRead, cancel);
            var cookie = response.Headers.TryGetValues("Set-Cookie", out var values) ? Cookie(values) : null;
            return (response.StatusCode == HttpStatusCode.OK ? cookie : null, pin ?? throw new VpnException(VpnError.UntrustedCertificate));
        }
        catch (HttpRequestException e)
        {
            throw new VpnException(untrusted ? VpnError.UntrustedCertificate : VpnError.ConnectFailed, e.Message);
        }
        catch (TaskCanceledException e) when (!cancel.IsCancellationRequested)
        {
            throw new VpnException(VpnError.ConnectFailed, e.Message);
        }
    }

    // "SVPNCOOKIE=değer"; FortiGate giriş yoksa aynı çerezi boş değerle siler.
    internal static string? Cookie(IEnumerable<string> setCookies) => setCookies
        .Select(c => c.Split(';')[0].Trim())
        .FirstOrDefault(c => c.StartsWith(CookieName + "=", StringComparison.Ordinal) && c.Length > CookieName.Length + 1);

    private static string Pin(X509Certificate certificate)
    {
        using var full = X509CertificateLoader.LoadCertificate(certificate.GetRawCertData());
        return "pin-sha256:" + Convert.ToBase64String(SHA256.HashData(full.PublicKey.ExportSubjectPublicKeyInfo()));
    }
}
