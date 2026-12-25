using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace WinDock.Services;

public sealed class ClipHistory
{
    public const int Capacity = 20;
    public const int MaxLength = 20000;
    const string CanInclude = "CanIncludeInClipboardHistory";
    static readonly string[] PrivateFormats = ["ExcludeClipboardContentFromMonitorProcessing", "Clipboard Viewer Ignore"];
    static readonly nint MessageOnly = new(-3);

    readonly List<string> items = [];
    HwndSource? listener;
    int holders;

    public static ClipHistory Shared { get; } = new();

    public event Action? Changed;

    public IReadOnlyList<string> Items => items;

    public static bool Accepts(string? text) => !string.IsNullOrWhiteSpace(text) && text.Length <= MaxLength;

    public static bool IsPrivate(IEnumerable<string> formats, uint? canInclude) =>
        canInclude is 0 || formats.Any(f => PrivateFormats.Contains(f, StringComparer.OrdinalIgnoreCase));

    public static uint? HistoryFlag(IEnumerable<string> formats, byte[]? data) =>
        data is { Length: >= 4 } ? BitConverter.ToUInt32(data, 0) : formats.Contains(CanInclude, StringComparer.OrdinalIgnoreCase) ? 0 : null;

    public void Add(string? text)
    {
        if (text is null || !Accepts(text)) return;
        items.Remove(text);
        items.Insert(0, text);
        if (items.Count > Capacity) items.RemoveRange(Capacity, items.Count - Capacity);
        Changed?.Invoke();
    }

    public void Remove(int index)
    {
        items.RemoveAt(index);
        Changed?.Invoke();
    }

    public void Clear()
    {
        if (items.Count == 0) return;
        items.Clear();
        Changed?.Invoke();
    }

    public void Hold()
    {
        if (holders++ == 0) Start();
    }

    public void Release()
    {
        if (--holders > 0) return;
        Stop();
        Clear();
    }

    public void Start()
    {
        if (listener is not null) return;
        listener = new HwndSource(new HwndSourceParameters("WinDock.ClipHistory") { ParentWindow = MessageOnly, WindowStyle = 0 });
        listener.AddHook(OnMessage);
        Native.AddClipboardFormatListener(listener.Handle);
    }

    public void Stop()
    {
        if (listener is null) return;
        Native.RemoveClipboardFormatListener(listener.Handle);
        listener.Dispose();
        listener = null;
    }

    nint OnMessage(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg == Native.WM_CLIPBOARDUPDATE) Capture();
        return 0;
    }

    void Capture()
    {
        try
        {
            var data = Clipboard.GetDataObject();
            if (data is null || !data.GetDataPresent(DataFormats.UnicodeText)) return;
            var formats = data.GetFormats();
            if (IsPrivate(formats, HistoryFlag(formats, (data.GetData(CanInclude) as MemoryStream)?.ToArray()))) return;
            Add(data.GetData(DataFormats.UnicodeText) as string);
        }
        catch (COMException) { }
    }
}
