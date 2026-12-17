using Avalonia.Controls;
using Avalonia.Threading;
using RdpNext.Vpn;

namespace RdpNext.App.Views;

// VPN'in web giriş sayfası. Giriş bitince sayfa 127.0.0.1:8020'ye döner; o adrese gidilmez, kimlik alınıp pencere kapanır.
public partial class VpnSignInWindow : Window
{
    public VpnSignInWindow() : this("")
    {
    }

    private readonly DispatcherTimer _fillTimer = new() { Interval = TimeSpan.FromMilliseconds(400) };
    private string _username;
    private string _password;
    private bool _isFilling;

    public VpnSignInWindow(string address, VpnCredentials? prefill = null)
    {
        InitializeComponent();
        (_username, _password) = (prefill?.Username ?? "", prefill?.Password ?? "");
        Title = string.Format(Strings.Strings.VpnSignInTitle, address);
        Web.NavigationStarted += (_, e) =>
        {
            if (FortiGateSignIn.CallbackId(e.Request) is not { } id)
                return;
            e.Cancel = true;
            SignInId = id;
            Dispatcher.UIThread.Post(Close);
        };
        _fillTimer.Tick += (_, _) => Fill();
        Closed += (_, _) => _fillTimer.Stop();
        if (address.Length > 0)
            Web.Source = FortiGateSignIn.StartUri(address);
        if (_username.Length > 0 || _password.Length > 0)
            _fillTimer.Start();
    }

    // Parola adımı sayfa değişmeden gelebildiği için kutular aralıklarla aranır.
    // Her bilgi bir kez yazılır; kullanıcı düzeltirse üstüne yazılmaz.
    private async void Fill()
    {
        if (_isFilling)
            return;
        _isFilling = true;
        try
        {
            var filled = await Web.InvokeScript(SignInFill.Script(_username, _password)) ?? "";
            if (filled.Contains(SignInFill.UsernameFilled))
                _username = "";
            if (filled.Contains(SignInFill.PasswordFilled))
                _password = "";
            if (_username.Length == 0 && _password.Length == 0)
                _fillTimer.Stop();
        }
        catch (Exception)
        {
            // Sayfa henüz hazır değil ya da değişiyor; sonraki denemede bakılır.
        }
        finally
        {
            _isFilling = false;
        }
    }

    // Giriş tamamlanmadan kapatıldıysa null.
    public string? SignInId { get; private set; }
}
