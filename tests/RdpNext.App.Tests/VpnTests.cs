using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using RdpNext.App.ViewModels;
using RdpNext.Core.Storage;
using RdpNext.Vpn;

namespace RdpNext.App.Tests;

public class VpnTests
{
    private const string Address = "vpn.example.com:8443";
    private readonly FakeVpn _vpn = new();
    private readonly List<FakeRdpSession> _rdp = [];
    private readonly List<FakeSshSession> _ssh = [];
    private readonly MainWindowViewModel _vm;
    private readonly string _path;

    public VpnTests()
    {
        var root = new Group();
        root.Add(new Server { Name = "web", Host = "10.0.0.1", Username = "u", Vpn = Address });
        root.Add(new Server { Name = "db", Host = "10.0.0.2", Username = "u", Vpn = Address, Screen = ScreenMode.FullScreen });
        root.Add(new Server { Name = "ssh", Host = "10.0.0.3", Port = 22, Protocol = Protocol.Ssh, Username = "u", Vpn = Address });
        root.Add(new Server { Name = "direct", Host = "10.0.0.4", Username = "u" });
        _path = TestWindows.FileWith(root);
        _vm = TestWindows.ViewModel(_path, _rdp, sshSessions: _ssh, vpn: new VpnService(_vpn, _vpn));
        foreach (var server in _vm.Tree.Root.AllServers())
            _vm.Secrets.SetPassword(server.Id, "pw");
    }

    private ServerNodeViewModel Node(string name) =>
        _vm.Tree.Node<ServerNodeViewModel>(_vm.Tree.Root.AllServers().First(s => s.Name == name).Id);

    private ConnectionTabViewModel Connect(string name)
    {
        _vm.ConnectCommand.Execute(Node(name));
        Dispatcher.UIThread.RunJobs();
        return _vm.Sessions.Find<ConnectionTabViewModel>(t => t.Server.Name == name)!;
    }

    private static void Until(Func<bool> done)
    {
        for (var i = 0; i < 200 && !done(); i++)
        {
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(10);
        }
        Assert.True(done());
    }

    [AvaloniaFact]
    public void ServerWithoutVpnConnectsDirectly()
    {
        Connect("direct");

        Assert.Null(_rdp.Single().Starts.Single().ProxyPort);
        Assert.Equal(0, _vpn.SignIns);
    }

    // Giriş bitmeden sunucuya hiç bağlanılmaz; bitince yerel porttan bağlanılır.
    [AvaloniaFact]
    public void RdpWaitsForSignIn()
    {
        var tab = Connect("web");
        Until(() => _vpn.SignIns == 1);
        Assert.Empty(_rdp);
        Assert.True(tab.ShowConnecting);

        _vpn.SignIn.SetResult("1");

        Until(() => _rdp.Count == 1);
        Assert.Equal(FakeVpn.Port, _rdp[0].Starts.Single().ProxyPort);
    }

    [AvaloniaFact]
    public void ServersShareOneVpnUntilLastCloses()
    {
        _vpn.SignIn.SetResult("1");
        var web = Connect("web");
        Until(() => _rdp.Count == 1);
        var ssh = Connect("ssh");
        Until(() => _ssh.Count == 1);

        Assert.Equal(1, _vpn.SignIns);
        Assert.Equal(FakeVpn.Port, _ssh[0].Starts.Single().ProxyPort);
        _vm.Sessions.Close(web);
        Assert.True(_vpn.IsAlive);
        _vm.Sessions.Close(ssh);
        Until(() => !_vpn.IsAlive);
    }

    // Kullanıcı giriş penceresini kapatırsa sunucuya doğrudan bağlanılmaz; sekmede sebep ve Reconnect görünür.
    [AvaloniaFact]
    public void CancelledSignInShowsReason()
    {
        _vpn.SignIn.SetResult(null);
        var tab = Connect("web");

        Until(() => tab.ShowDisconnected);
        Assert.Empty(_rdp);
        Assert.Equal("VPN sign-in was cancelled.", tab.FailureReason);

        _vpn.SignIn = new TaskCompletionSource<string?>();
        _vpn.SignIn.SetResult("1");
        tab.ReconnectCommand.Execute(null);
        Until(() => _rdp.Count == 1);
    }

    [AvaloniaFact]
    public void ClosingTabWhileSigningInStartsNothing()
    {
        var tab = Connect("web");
        Until(() => _vpn.SignIns == 1);

        _vm.Sessions.Close(tab);

        Until(() => _vpn.Cancelled);
        Dispatcher.UIThread.RunJobs();
        Assert.Empty(_rdp);
    }

    // Tam ekran penceresi giriş penceresini örtmesin.
    [AvaloniaFact]
    public void FullScreenOpensAfterSignIn()
    {
        Connect("db");
        Until(() => _vpn.SignIns == 1);
        Assert.Empty(_vm.Sessions.Windows);

        _vpn.SignIn.SetResult("1");

        Until(() => _vm.Sessions.Windows.Count == 1);
    }

    [AvaloniaFact]
    public void EditorSavesNormalizedAddress()
    {
        _vm.EditServer(Node("direct"));
        var editor = Assert.IsType<ServerEditorViewModel>(_vm.Sessions.Selected);
        editor.ShowVpn = true;
        Assert.False(editor.ShowGeneral);
        editor.Vpn = "not valid";
        Assert.False(editor.SaveCommand.CanExecute(null));

        editor.Vpn = "https://VPN.example.com:8443/";
        editor.SaveCommand.Execute(null);

        Assert.Equal(Address, new ConnectionStore(_path).Load().Root.AllServers().Single(s => s.Name == "direct").Vpn);
        editor.ShowAdvanced = true;
        Assert.False(editor.ShowVpn);
        editor.ShowGeneral = true;
        Assert.False(editor.ShowAdvanced);
    }

    [AvaloniaFact]
    public void PasswordSignInIsSavedAndUsed()
    {
        var node = Node("direct");
        _vm.EditServer(node);
        var editor = Assert.IsType<ServerEditorViewModel>(_vm.Sessions.Selected);
        editor.Vpn = Address;
        editor.IsVpnPassword = true;
        Assert.False(editor.SaveCommand.CanExecute(null));
        editor.VpnUsername = "ali";
        editor.VpnPassword = "vpn-pw";
        editor.SaveCommand.Execute(null);

        Assert.DoesNotContain("vpn-pw", File.ReadAllText(_path));
        Assert.Equal("pw", _vm.Secrets.GetPassword(node.Server.Id));
        Connect("direct");
        Until(() => _rdp.Count == 1);
        Assert.Equal(("ali", "vpn-pw"), (_vpn.Credentials!.Username, _vpn.Credentials.Password));
        Assert.Equal(0, _vpn.SignIns);

        editor.Vpn = "";
        editor.SaveCommand.Execute(null);
        Assert.Null(node.Server.VpnUsername);
        Assert.Null(_vm.Secrets.GetPassword(node.Server.VpnSecretId));
    }

    // SSO'da bilgiler isteğe bağlıdır; kayıtlıysa giriş sayfasına verilir, web girişi yine sorulur.
    [AvaloniaFact]
    public void SsoCredentialsAreSavedAndPrefilled()
    {
        var node = Node("web");
        _vm.EditServer(node);
        var editor = Assert.IsType<ServerEditorViewModel>(_vm.Sessions.Selected);
        Assert.True(editor.IsVpnSso);
        Assert.True(editor.SaveCommand.CanExecute(null));
        editor.VpnUsername = "ali@example.com";
        editor.VpnPassword = "sso-pw";
        editor.SaveCommand.Execute(null);

        Assert.DoesNotContain("sso-pw", File.ReadAllText(_path));
        _vm.Sessions.Close(editor);
        _vm.EditServer(node);
        editor = Assert.IsType<ServerEditorViewModel>(_vm.Sessions.Selected);
        Assert.Equal(("ali@example.com", "sso-pw"), (editor.VpnUsername, editor.VpnPassword));

        _vpn.SignIn.SetResult("1");
        Connect("web");
        Until(() => _rdp.Count == 1);
        Assert.Equal(1, _vpn.SignIns);
        Assert.Null(_vpn.Credentials);
        Assert.Equal(("ali@example.com", "sso-pw"), (_vpn.Prefill!.Username, _vpn.Prefill.Password));
    }

    [AvaloniaFact]
    public void MissingPasswordShowsReason()
    {
        Node("web").Server.VpnAuth = VpnAuth.Password;

        var tab = Connect("web");

        Until(() => tab.ShowDisconnected);
        Assert.StartsWith("Enter the VPN user", tab.FailureReason);
        Assert.Empty(_rdp);
    }

    private sealed class FakeVpn : IVpnSignIn, IVpnConnector, IVpnTunnel
    {
        public const int Port = 4321;

        public TaskCompletionSource<string?> SignIn { get; set; } = new();

        public int SignIns { get; private set; }

        public bool Cancelled { get; private set; }

        public int ProxyPort => Port;

        public bool IsAlive { get; private set; }

        public async Task<string?> SignInAsync(string address, VpnCredentials? prefill, CancellationToken cancel)
        {
            SignIns++;
            Prefill = prefill;
            await using var _ = cancel.Register(() =>
            {
                Cancelled = true;
                SignIn.TrySetResult(null);
            });
            return await SignIn.Task;
        }

        public VpnCredentials? Credentials { get; private set; }

        public VpnCredentials? Prefill { get; private set; }

        public Task<IVpnTunnel> ConnectAsync(string address, VpnCredentials credentials, CancellationToken cancel)
        {
            Credentials = credentials;
            return ConnectAsync(address, "", cancel);
        }

        public Task<IVpnTunnel> ConnectAsync(string address, string signInId, CancellationToken cancel)
        {
            IsAlive = true;
            return Task.FromResult<IVpnTunnel>(this);
        }

        public void Dispose() => IsAlive = false;
    }
}
