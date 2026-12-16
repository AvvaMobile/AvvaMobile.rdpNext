using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RdpNext.Core.Model;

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

    // Bağlanılamadıysa sebebin açıklaması ve teknik ayrıntısı (hata metni, adı, kodu); bilinmiyorsa null.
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

    public override void OnClosed()
    {
        Server.PropertyChanged -= OnServerChanged;
        Server.State = null;
    }
}
