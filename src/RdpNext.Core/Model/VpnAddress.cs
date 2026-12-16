namespace RdpNext.Core.Model;

// FortiGate VPN adresi: "sunucu:port". Yapıştırılan "https://" ve sondaki yol atılır, port yoksa 443.
public static class VpnAddress
{
    private const int DefaultPort = 443;

    // Boş ya da geçersiz adreste null.
    public static string? Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        var value = text.Trim();
        if (!value.Contains("://"))
            value = "https://" + value;
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || uri.UserInfo.Length > 0
            || uri.HostNameType is not (UriHostNameType.Dns or UriHostNameType.IPv4) || uri.Port is < 1 or > 65535)
            return null;
        return $"{uri.IdnHost.ToLowerInvariant()}:{(uri.IsDefaultPort ? DefaultPort : uri.Port)}";
    }
}
