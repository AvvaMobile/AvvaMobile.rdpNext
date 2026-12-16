using RdpNext.Rdp;

namespace RdpNext.App.Tests;

// Gerçek bağlantı açmayan oturum: çağrıları kaydeder, olayları testin istediği an tetikler.
public sealed class FakeRdpSession : IRdpSession
{
    public List<RdpConnectOptions> Starts { get; } = [];

    public List<(RdpMouseFlags Flags, int X, int Y)> Mouse { get; } = [];

    public List<(ushort Code, bool Extended, bool Down)> Keys { get; } = [];

    public List<char> Text { get; } = [];

    public List<(int Delta, bool Horizontal)> Wheel { get; } = [];

    public List<(int Width, int Height)> Resizes { get; } = [];

    public string? LocalClipboard { get; private set; }

    public bool Disposed { get; private set; }

    public Func<RdpCertificate, Task<bool>>? VerifyCertificate { get; set; }

    public event Action<string?>? RemoteClipboardText;

    public event Action<IReadOnlyList<string>>? RemoteClipboardFiles;

    public event Action? RemoteClipboardTooLarge;

    public event Action<RdpPointer?>? PointerChanged;

    public event Action? Connected;

    public event Action<RdpFrame>? Frame;

    public event Action<RdpEndReason, RdpError?>? Ended;

    public void Start(RdpConnectOptions options) => Starts.Add(options);

    public void SendMouse(RdpMouseFlags flags, int x, int y) => Mouse.Add((flags, x, y));

    public void SendKey(ushort code, bool extended, bool down) => Keys.Add((code, extended, down));

    public void SendUnicode(char c) => Text.Add(c);

    public void SendWheel(int delta, bool horizontal, int x, int y) => Wheel.Add((delta, horizontal));

    public void Resize(int width, int height) => Resizes.Add((width, height));

    public int LocalClipboardSets { get; private set; }

    public IReadOnlyList<string> LocalFiles { get; private set; } = [];

    public void SetLocalClipboard(string? text, IReadOnlyList<string> files)
    {
        LocalClipboard = text;
        LocalFiles = files;
        LocalClipboardSets++;
    }

    public void Dispose() => Disposed = true;

    public void RaiseClipboardFiles(IReadOnlyList<string> files) => RemoteClipboardFiles?.Invoke(files);

    public void RaiseClipboardTooLarge() => RemoteClipboardTooLarge?.Invoke();

    public void RaiseClipboardText(string? text) => RemoteClipboardText?.Invoke(text);

    public void RaisePointer(RdpPointer? pointer) => PointerChanged?.Invoke(pointer);

    public void RaiseConnected() => Connected?.Invoke();

    public void RaiseEnded(RdpEndReason reason, RdpError? error = null) => Ended?.Invoke(reason, error);

    public unsafe void RaiseFrame(byte[] bgra, int width, int height)
    {
        fixed (byte* p = bgra)
            Frame?.Invoke(new RdpFrame((IntPtr)p, width, height, width * 4, 0, 0, width, height));
    }
}
