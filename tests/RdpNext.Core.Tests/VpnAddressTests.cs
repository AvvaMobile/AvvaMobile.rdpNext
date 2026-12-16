using RdpNext.Core.Model;

namespace RdpNext.Core.Tests;

public class VpnAddressTests
{
    [Theory]
    [InlineData("vpn.example.com:8443", "vpn.example.com:8443")]
    [InlineData("  VPN.Example.com ", "vpn.example.com:443")]
    [InlineData("https://vpn.example.com:8443/remote/login?lang=en", "vpn.example.com:8443")]
    [InlineData("10.0.0.1:10443", "10.0.0.1:10443")]
    public void IsNormalized(string text, string expected) => Assert.Equal(expected, VpnAddress.Normalize(text));

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("http://vpn.example.com")]
    [InlineData("vpn.example.com:99999")]
    [InlineData("two words")]
    [InlineData("user@vpn.example.com")]
    public void InvalidIsNull(string? text) => Assert.Null(VpnAddress.Normalize(text));
}
