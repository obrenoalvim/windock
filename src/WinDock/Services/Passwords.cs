using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Windows;

namespace WinDock.Services;

public sealed record PasswordOptions(int Length, bool Upper, bool Digits, bool Symbols, bool AvoidAmbiguous);

public static class Passwords
{
    public const int MinLength = 8;
    public const int MaxLength = 64;
    public const int DefaultLength = 20;

    const string Lower = "abcdefghijklmnopqrstuvwxyz";
    const string Upper = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
    const string Digits = "0123456789";
    const string Symbols = "!@#$%&*-_=+?";
    const string Ambiguous = "0O1lI";

    public static PasswordOptions Read(string? text)
    {
        var parts = (text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var length = parts.Length > 0 && int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var n)
            ? Math.Clamp(n, MinLength, MaxLength)
            : DefaultLength;
        return new PasswordOptions(length, Flag(parts, 1, true), Flag(parts, 2, true), Flag(parts, 3, true), Flag(parts, 4, false));
    }

    public static string Format(PasswordOptions options) =>
        $"{options.Length} {Bit(options.Upper)} {Bit(options.Digits)} {Bit(options.Symbols)} {Bit(options.AvoidAmbiguous)}";

    public static string Generate(PasswordOptions options)
    {
        var sets = new List<string> { Lower };
        if (options.Upper) sets.Add(Upper);
        if (options.Digits) sets.Add(Digits);
        if (options.Symbols) sets.Add(Symbols);
        if (options.AvoidAmbiguous) sets = sets.Select(Without).ToList();

        var all = string.Concat(sets);
        var chars = new char[options.Length];
        for (var i = 0; i < sets.Count; i++) chars[i] = Pick(sets[i]);
        for (var i = sets.Count; i < chars.Length; i++) chars[i] = Pick(all);
        Shuffle(chars);
        return new string(chars);
    }

    public static DataObject Package(string text)
    {
        var data = new DataObject(DataFormats.UnicodeText, text);
        data.SetData("ExcludeClipboardContentFromMonitorProcessing", Zero(4));
        data.SetData("CanIncludeInClipboardHistory", Zero(4));
        data.SetData("CanUploadToCloudClipboard", Zero(4));
        return data;
    }

    static bool Flag(string[] parts, int index, bool fallback) =>
        parts.Length > index && parts[index] is "0" or "1" ? parts[index] == "1" : fallback;

    static string Bit(bool on) => on ? "1" : "0";

    static string Without(string set) => new(set.Where(c => !Ambiguous.Contains(c)).ToArray());

    static char Pick(string set) => set[RandomNumberGenerator.GetInt32(set.Length)];

    static void Shuffle(char[] chars)
    {
        for (var i = chars.Length - 1; i > 0; i--)
        {
            var j = RandomNumberGenerator.GetInt32(i + 1);
            (chars[i], chars[j]) = (chars[j], chars[i]);
        }
    }

    static MemoryStream Zero(int bytes) => new(new byte[bytes]);
}
