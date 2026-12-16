using Avalonia.Controls;
using RdpNext.Vpn;

namespace RdpNext.App.Views;

// VPN'in web giriş sayfası. Giriş bitince sayfa 127.0.0.1:8020'ye döner; o adrese gidilmez, kimlik alınıp pencere kapanır.
public partial class VpnSignInWindow : Window
{
    public VpnSignInWindow() : this("")
    {
    }

    public VpnSignInWindow(string address)
    {
        InitializeComponent();
        Title = string.Format(Strings.Strings.VpnSignInTitle, address);
        Web.NavigationStarted += (_, e) =>
        {
            if (FortiGateSignIn.CallbackId(e.Request) is not { } id)
                return;
            e.Cancel = true;
            SignInId = id;
            Avalonia.Threading.Dispatcher.UIThread.Post(Close);
        };
        if (address.Length > 0)
            Web.Source = FortiGateSignIn.StartUri(address);
    }

    // Giriş tamamlanmadan kapatıldıysa null.
    public string? SignInId { get; private set; }
}
