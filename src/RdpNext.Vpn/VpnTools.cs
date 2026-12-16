namespace RdpNext.Vpn;

// VPN'i kuran araçlar: önce uygulamanın yanındaki "vpn" klasörü, yoksa Homebrew.
public sealed record VpnTools(string OpenConnect, string OcProxy)
{
    private static readonly string[] Folders = [Path.Combine(AppContext.BaseDirectory, "vpn"), "/opt/homebrew/bin", "/usr/local/bin"];

    public static VpnTools? Find() => Find(Folders);

    internal static VpnTools? Find(IEnumerable<string> folders) => folders
        .Select(f => new VpnTools(Path.Combine(f, "openconnect"), Path.Combine(f, "ocproxy")))
        .FirstOrDefault(t => File.Exists(t.OpenConnect) && File.Exists(t.OcProxy));
}
