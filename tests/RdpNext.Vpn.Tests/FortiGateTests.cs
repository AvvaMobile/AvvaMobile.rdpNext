namespace RdpNext.Vpn.Tests;

public class FortiGateTests
{
    [Fact]
    public void CallbackGivesId() =>
        Assert.Equal("4-ab+c", FortiGateSignIn.CallbackId(new Uri("http://127.0.0.1:8020/?id=4-ab%2Bc")));

    [Theory]
    [InlineData("https://vpn.example.com:8443/remote/saml/login?id=1")]
    [InlineData("http://127.0.0.1:9000/?id=1")]
    [InlineData("http://127.0.0.1:8020/?id=")]
    [InlineData("http://evil.example.com:8020/?id=1")]
    public void OtherPagesAreNotCallback(string uri) => Assert.Null(FortiGateSignIn.CallbackId(new Uri(uri)));

    [Fact]
    public void EmptyCookieIsIgnored()
    {
        Assert.Null(FortiGateConnector.Cookie(["SVPNCOOKIE=; path=/; secure", "SVPNNETWORKCOOKIE=x"]));
        Assert.Equal("SVPNCOOKIE=abc", FortiGateConnector.Cookie([" SVPNCOOKIE=; path=/", "SVPNCOOKIE=abc; path=/; secure"]));
    }
}
