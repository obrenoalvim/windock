using System.Security.Cryptography;
using System.Text;
using System.Windows;
using WinDock.Models;

namespace WinDock.Services;

public static class SiteDrop
{
    public const string AppIdPrefix = "WinDock.Site.";

    const int MaxName = 60, GroupHeader = 4, DescriptorName = 72, NameChars = 260;

    public static PinItem? FromDrop(IDataObject data) =>
        data.GetData(DataFormats.FileDrop) is string[] files && !files.All(IsBrowserLink) ? null : FromFormats(format => Bytes(data, format));

    public static bool IsBrowserLink(string file) =>
        file.EndsWith(".url", StringComparison.OrdinalIgnoreCase) && file.StartsWith(Path.GetTempPath(), StringComparison.OrdinalIgnoreCase);

    public static PinItem? FromFormats(Func<string, byte[]?> read)
    {
        var title = MozTitle(read("text/x-moz-url")) ?? GroupName(read("FileGroupDescriptorW"));
        var text = Text(read("UnicodeText"));
        return Pin(Text(read("UniformResourceLocatorW")), title)
            ?? (text?.Any(char.IsWhiteSpace) == true ? null : Pin(text, title));
    }

    public static PinItem? Pin(string? url, string? title)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")) return null;
        var host = uri.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? uri.Host[4..] : uri.Host;
        var name = title?.Trim() is { Length: > 0 } t ? t : host;
        var id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(uri.AbsoluteUri)))[..16];
        return new PinItem
        {
            Name = name.Length > MaxName ? name[..(char.IsHighSurrogate(name[MaxName - 1]) ? MaxName - 1 : MaxName)].TrimEnd() : name,
            Target = Catalog.Explorer,
            Args = uri.AbsoluteUri,
            AppId = AppIdPrefix + id
        };
    }

    static byte[]? Bytes(IDataObject data, string format) => data.GetData(format) switch
    {
        MemoryStream stream => stream.ToArray(),
        byte[] bytes => bytes,
        string text => Encoding.Unicode.GetBytes(text),
        _ => null
    };

    static string? Text(byte[]? bytes) => bytes is null ? null : Encoding.Unicode.GetString(bytes).Split('\0')[0].Trim();

    static string? MozTitle(byte[]? bytes) => Text(bytes)?.Split('\n') is { Length: > 1 } lines ? lines[1].Trim() : null;

    static string? GroupName(byte[]? bytes)
    {
        const int start = GroupHeader + DescriptorName, length = NameChars * 2;
        if (bytes is not { Length: >= start + length } || BitConverter.ToUInt32(bytes) == 0) return null;
        var name = Text(bytes[start..(start + length)]);
        return name is not null && name.EndsWith(".url", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
    }
}
