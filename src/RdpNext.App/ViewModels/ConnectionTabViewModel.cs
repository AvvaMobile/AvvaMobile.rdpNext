using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RdpNext.Core.Model;
using RdpNext.Vpn;

namespace RdpNext.App.ViewModels;

public enum SessionState
{
    Connecting,
    Connected,
    Disconnected,
}

// Bir sunucunun bağlantı sekmesi (RDP ya da SSH): durum, kullanıcı adı/şifre sorusu, Reconnect.
// Protokole özgü bağlanma türeyen sınıftadır.
public abstract partial class ConnectionTabViewModel : TabViewModel
{
    protected ConnectionTabViewModel(ServerNodeViewModel server)
    {
        Server = server;
        server.State = SessionState.Connecting;
        server.PropertyChanged += OnServerChanged;
    }

    // Sunucunun adı, rengi ya da ikonu değişince sekme de güncellenir. Sekme kapanınca bağ çözülür.
    private void OnServerChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ServerNodeViewModel.State) or nameof(ServerNodeViewModel.IsConnected)
            or nameof(ServerNodeViewModel.IsConnecting) or nameof(ServerNodeViewModel.IsDisconnected))
            return;
        TitleChanged();
        OnPropertyChanged(nameof(Color));
        OnPropertyChanged(nameof(Icon));
    }

    public ServerNodeViewModel Server { get; }

    public override string Title => Server.Name;

    public override ServerColor? Color => Server.Color;

    public override ServerIcon Icon => Server.Icon;

    public override bool CanReconnect => true;

    // Sekmenin bağlandığı protokol; sunucu kaydı sonradan değişirse sekme eskir.
    protected abstract Protocol Protocol { get; }

    public bool IsStale => Server.Server.Protocol != Protocol;

    public string ConnectingTitle => string.Format(Strings.Strings.ConnectingTo, Title);

    // "Bağlanıyor" yazısı soru kartı açıkken gizlenir.
    public bool ShowConnecting => State == SessionState.Connecting && !IsAskingCredentials && !HasPrompt;

    public bool ShowDisconnected => State == SessionState.Disconnected && !IsAskingCredentials && !HasPrompt;

    // Koptu kartındaki yazı; bağlantı hatasına göre değişebilir.
    [ObservableProperty]
    private string _disconnectedTitle = Strings.Strings.ConnectionLost;

    // Bağlanılamadıysa FreeRDP'nin hata metni, altında hata adı ve kodu; bilinmiyorsa null.
    [ObservableProperty]
    private string? _failureReason;

    [ObservableProperty]
    private string? _failureDetail;

    // Protokole özgü bir soru kartı (sertifika, sunucu anahtarı, anahtar parolası) açık mı.
    protected virtual bool HasPrompt => false;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowConnecting), nameof(ShowDisconnected))]
    private SessionState _state = SessionState.Connecting;

    partial void OnStateChanged(SessionState value) => Server.State = value;

    // Sekme kendini kapatmak istiyor (sertifika reddedildi gibi).
    public event Action? CloseRequested;

    // Sunucu kaydı değişti (güvenilen sertifika gibi); diske yazılmalı.
    public event Action? ServerChanged;

    // Sunucunun protokolü değişti; sekme kapatılıp yeni protokolle açılmalı.
    public event Action? ReopenRequested;

    protected void RequestClose() => CloseRequested?.Invoke();

    protected void RaiseServerChanged() => ServerChanged?.Invoke();

    // Kullanıcı adı ve şifre soruluyor (bulunamadı ya da sunucu reddetti).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowConnecting), nameof(ShowDisconnected))]
    private bool _isAskingCredentials;

    [ObservableProperty]
    private string _promptUsername = "";

    [ObservableProperty]
    private string _promptPassword = "";

    [ObservableProperty]
    private string _promptDomain = "";

    [ObservableProperty]
    private bool _promptSave;

    public string SignInTitle => string.Format(Strings.Strings.SignInTo, Title);

    // Soru kartında domain alanı görünür mü (SSH'de yok).
    public virtual bool PromptShowsDomain => true;

    // Soru kartı şifre ister mi (SSH anahtarla girişte istemez).
    public virtual bool PromptNeedsPassword => true;

    // "Save" işaretliyken girilen kullanıcı, şifre ve domain; sunucuya yazılmalı. Şifre istenmediyse null.
    public event Action<string, string?, string?>? CredentialsSaved;

    protected void AskCredentials(string? username, string? domain)
    {
        PromptUsername = username ?? "";
        PromptDomain = domain ?? "";
        PromptPassword = "";
        PromptSave = false;
        IsAskingCredentials = true;
    }

    [RelayCommand]
    private void SignIn()
    {
        if (string.IsNullOrWhiteSpace(PromptUsername) || (PromptNeedsPassword && PromptPassword.Length == 0))
            return;
        var (username, password) = (PromptUsername.Trim(), PromptPassword);
        var domain = !PromptShowsDomain || string.IsNullOrWhiteSpace(PromptDomain) ? null : PromptDomain.Trim();
        IsAskingCredentials = false;
        PromptPassword = "";
        if (PromptSave)
            CredentialsSaved?.Invoke(username, PromptNeedsPassword ? password : null, domain);
        StartWith(username, password, domain);
    }

    [RelayCommand]
    private void CancelSignIn()
    {
        IsAskingCredentials = false;
        RequestClose();
    }

    // Sorudan gelen bilgilerle bağlanır.
    protected abstract void StartWith(string username, string password, string? domain);

    // Kopan oturum aynı sekmede, aynı bilgilerle yeniden açılır. Soru kartı açıkken yok sayılır.
    [RelayCommand]
    private void Reconnect()
    {
        if (IsAskingCredentials || HasPrompt)
            return;
        if (IsStale)
            ReopenRequested?.Invoke();
        else
            ReconnectCore();
    }

    // İlk bağlanma başarısızsa "Could not connect", kurulmuş bağlantı koptuysa "Connection lost".
    protected void ShowEnded(bool connectFailed, string? reason = null, string? detail = null)
    {
        DisconnectedTitle = connectFailed ? Strings.Strings.CouldNotConnect : Strings.Strings.ConnectionLost;
        FailureReason = reason;
        FailureDetail = detail;
        State = SessionState.Disconnected;
    }

    protected abstract void ReconnectCore();

    // Sunucu VPN istiyorsa kullanılır; ana pencere verir.
    public VpnService? Vpn { get; set; }

    // Sunucunun kayıtlı VPN parolası; yoksa null.
    public Func<string?>? VpnPassword { get; set; }

    private IVpnLease? _vpnLease;
    // VPN bu ayarla açıldı; ayar değişirse eskisi bırakılır.
    private (string? Address, VpnAuth Auth, string? Username) _vpnSettings;
    private CancellationTokenSource? _vpnWait;

    // VPN'in açılması (web girişi dahil) bekleniyor; oturum henüz başlamadı.
    public bool IsOpeningVpn => _vpnWait is not null;

    // VPN açıldı, sunucuya bağlanma başlıyor.
    public event Action? VpnOpened;

    // Sunucu VPN istemiyorsa connect hemen (null ile), istiyorsa VPN açılınca yerel SOCKS portuyla çağrılır.
    // VPN açılamazsa sunucuya doğrudan bağlanılmaz.
    protected async void ThroughVpn(Action<int?> connect)
    {
        _vpnWait?.Cancel();
        _vpnWait = null;
        var address = Server.Server.Vpn;
        var isSso = Server.Server.VpnAuth == VpnAuth.Sso;
        // SSO'da kayıtlı kullanıcı yalnız sayfayı doldurur; değişmesi açık VPN'i bıraktırmaz.
        var settings = (address, Server.Server.VpnAuth, isSso ? null : Server.Server.VpnUsername);
        if (settings != _vpnSettings || _vpnLease is { IsAlive: false })
            ReleaseVpn();
        if (address is null || _vpnLease is not null)
        {
            connect(_vpnLease?.ProxyPort);
            return;
        }

        State = SessionState.Connecting;
        var wait = _vpnWait = new CancellationTokenSource();
        IVpnLease? lease = null;
        string? failure = null;
        try
        {
            lease = Vpn is null ? throw new VpnException(VpnError.ToolsMissing) : await Vpn.AcquireAsync(address, isSso ? null : VpnSignIn(), wait.Token, isSso ? VpnPrefill() : null);
            if (lease is null)
                failure = Strings.Strings.VpnSignInCancelled;
        }
        catch (OperationCanceledException)
        {
            failure = Strings.Strings.VpnSignInCancelled;
        }
        catch (VpnException e)
        {
            failure = VpnFailure(e);
        }
        // Beklerken sekme kapandı ya da yeniden bağlanıldı.
        if (_vpnWait != wait)
        {
            lease?.Dispose();
            return;
        }
        _vpnWait = null;
        if (lease is null)
        {
            ShowEnded(true, failure);
            return;
        }
        (_vpnLease, _vpnSettings) = (lease, settings);
        connect(lease.ProxyPort);
        VpnOpened?.Invoke();
    }

    // Parolayla girişte bilgiler eksikse sunucuya hiç gidilmez.
    private VpnCredentials VpnSignIn() => Server.Server.VpnUsername is { } username && VpnPassword?.Invoke() is { Length: > 0 } password
        ? new VpnCredentials(username, password)
        : throw new VpnException(VpnError.CredentialsMissing);

    // SSO sayfasına yazılacak bilgiler; kayıtlı olmayan boş kalır.
    private VpnCredentials VpnPrefill() => new(Server.Server.VpnUsername ?? "", VpnPassword?.Invoke() ?? "");

    private static string VpnFailure(VpnException e)
    {
        var text = e.Error switch
        {
            VpnError.ToolsMissing => Strings.Strings.VpnToolsMissing,
            VpnError.CredentialsMissing => Strings.Strings.VpnCredentialsMissing,
            VpnError.UntrustedCertificate => Strings.Strings.VpnUntrusted,
            VpnError.SignInRejected => Strings.Strings.VpnRejected,
            _ => Strings.Strings.VpnFailed,
        };
        return e.Error == VpnError.ConnectFailed && e.Detail is { } detail ? text + "\n" + detail : text;
    }

    private void ReleaseVpn()
    {
        _vpnLease?.Dispose();
        _vpnLease = null;
        _vpnSettings = default;
    }

    // Türeyen sınıf oturumunu kapattıktan sonra çağırır.
    public override void OnClosed()
    {
        _vpnWait?.Cancel();
        _vpnWait = null;
        ReleaseVpn();
        Server.PropertyChanged -= OnServerChanged;
        Server.State = null;
    }
}
