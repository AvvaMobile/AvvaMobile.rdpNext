namespace RdpNext.Vpn;

// FortiGate'in web (SAML) girişi: giriş sayfası StartUri'de başlar, sonunda 127.0.0.1:8020/?id=... adresine döner.
public static class FortiGateSignIn
{
    private const int CallbackPort = 8020;

    public static Uri StartUri(string address) => new($"https://{address}/remote/saml/start?redirect=1");

    // Adres dönüş adresiyse içindeki kimlik; değilse null.
    public static string? CallbackId(Uri? uri)
    {
        if (uri is null || uri.Scheme != Uri.UriSchemeHttp || uri.Host is not ("127.0.0.1" or "localhost") || uri.Port != CallbackPort)
            return null;
        foreach (var pair in uri.Query.TrimStart('?').Split('&'))
            if (pair.StartsWith("id=", StringComparison.Ordinal) && pair.Length > 3)
                return Uri.UnescapeDataString(pair[3..]);
        return null;
    }
}
