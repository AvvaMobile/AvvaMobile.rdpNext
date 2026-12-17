using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using RdpNext.App.Views;
using RdpNext.Vpn;

namespace RdpNext.App.Services;

// Öndeki pencerenin üstünde VPN'in web giriş sayfasını açar.
public sealed class VpnSignInService : IVpnSignIn
{
    public async Task<string?> SignInAsync(string address, VpnCredentials? prefill, CancellationToken cancel)
    {
        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime { MainWindow: { } main } desktop)
            return null;
        var owner = desktop.Windows.FirstOrDefault(w => w.IsActive) ?? main;
        var window = new VpnSignInWindow(address, prefill);
        await using var _ = cancel.Register(() => Avalonia.Threading.Dispatcher.UIThread.Post(window.Close));
        var closed = new TaskCompletionSource();
        window.Closed += (_, _) => closed.TrySetResult();
        window.Show(owner);
        await closed.Task;
        return window.SignInId;
    }
}
