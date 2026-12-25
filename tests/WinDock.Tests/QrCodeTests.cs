using System.Text;
using WinDock.Services;

namespace WinDock.Tests;

public class QrCodeTests
{
    static readonly int[] Capacity = [14, 26, 42, 62, 84, 106, 122, 152, 180, 213];
    static readonly int[] DataCodewords = [16, 28, 44, 64, 86, 108, 124, 154, 182, 216];
    static readonly int[] EccCodewords = [10, 16, 26, 18, 24, 16, 18, 22, 22, 26];
    static readonly int[] BlockCounts = [1, 1, 1, 2, 2, 4, 4, 4, 5, 5];
    static readonly int[][] Alignments =
    [
        [], [6, 18], [6, 22], [6, 26], [6, 30], [6, 34], [6, 22, 38], [6, 24, 42], [6, 26, 46], [6, 28, 50]
    ];
    static readonly int[] KnownFormats = [0x5412, 0x5125, 0x5E7C, 0x5B4B, 0x45F9, 0x40CE, 0x4F97, 0x4AA0];

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    public void Matrix_has_the_size_of_its_version_and_every_version_round_trips(int version)
    {
        var text = Text(Capacity[version - 1]);
        var modules = QrCode.Encode(text);
        Assert.NotNull(modules);
        Assert.Equal(17 + 4 * version, modules!.GetLength(0));
        Assert.Equal(text, Decode(modules));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(9)]
    public void The_smallest_version_that_fits_is_used(int version)
    {
        var modules = QrCode.Encode(Text(Capacity[version - 1] + 1));
        Assert.NotNull(modules);
        Assert.Equal(17 + 4 * (version + 1), modules!.GetLength(0));
    }

    [Fact]
    public void Two_hundred_thirteen_bytes_fit_and_two_hundred_fourteen_do_not()
    {
        Assert.NotNull(QrCode.Encode(Text(213)));
        Assert.Null(QrCode.Encode(Text(214)));
    }

    [Fact]
    public void Accents_count_by_their_utf8_bytes()
    {
        var fits = string.Concat(Enumerable.Repeat("é", 106));
        Assert.Equal(fits, Decode(QrCode.Encode(fits)!));
        Assert.Null(QrCode.Encode(string.Concat(Enumerable.Repeat("é", 107))));
    }

    [Fact]
    public void Accented_text_and_links_round_trip()
    {
        const string text = "Café, ação e açúcar: https://exemplo.com/página?x=1&y=2";
        Assert.Equal(text, Decode(QrCode.Encode(text)!));
    }

    [Fact]
    public void Empty_text_has_no_code()
    {
        Assert.Null(QrCode.Encode(""));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(7)]
    [InlineData(10)]
    public void Timing_patterns_and_the_dark_module_are_in_place(int version)
    {
        var m = Encode(version);
        var n = m.GetLength(0);
        for (var i = 8; i < n - 8; i++)
        {
            Assert.Equal(i % 2 == 0, m[6, i]);
            Assert.Equal(i % 2 == 0, m[i, 6]);
        }
        Assert.True(m[n - 8, 8]);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(6)]
    [InlineData(10)]
    public void Finder_patterns_and_separators_sit_in_three_corners(int version)
    {
        var m = Encode(version);
        var n = m.GetLength(0);
        foreach (var (top, left) in new[] { (0, 0), (0, n - 7), (n - 7, 0) })
            for (var dr = -1; dr <= 7; dr++)
                for (var dc = -1; dc <= 7; dc++)
                {
                    var r = top + dr;
                    var c = left + dc;
                    if (r < 0 || r >= n || c < 0 || c >= n) continue;
                    var inside = dr >= 0 && dr <= 6 && dc >= 0 && dc <= 6;
                    var ring = dr is 0 or 6 || dc is 0 or 6;
                    var center = dr is >= 2 and <= 4 && dc is >= 2 and <= 4;
                    Assert.Equal(inside && (ring || center), m[r, c]);
                }
    }

    [Theory]
    [InlineData(2)]
    [InlineData(7)]
    [InlineData(10)]
    public void Alignment_patterns_are_drawn_with_light_ring_and_dark_center(int version)
    {
        var m = Encode(version);
        var centers = Alignments[version - 1];
        foreach (var y in centers)
            foreach (var x in centers)
            {
                if ((y == 6 && (x == 6 || x == centers[^1])) || (x == 6 && y == centers[^1])) continue;
                for (var dr = -2; dr <= 2; dr++)
                    for (var dc = -2; dc <= 2; dc++)
                        Assert.Equal(Math.Max(Math.Abs(dr), Math.Abs(dc)) != 1, m[y + dr, x + dc]);
            }
    }

    [Theory]
    [InlineData(7, 0x07C94)]
    [InlineData(8, 0x085BC)]
    [InlineData(9, 0x09A99)]
    [InlineData(10, 0x0A4D3)]
    public void Version_information_matches_the_standard(int version, int expected)
    {
        var m = Encode(version);
        var n = m.GetLength(0);
        var bits = 0;
        for (var i = 0; i < 18; i++)
            if (m[n - 11 + i % 3, i / 3]) bits |= 1 << i;
        Assert.Equal(expected, bits);
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    [InlineData(2.0)]
    public void Panel_picture_uses_whole_physical_pixels_per_module_at_any_screen_scale(double dpiScale)
    {
        foreach (var version in new[] { 1, 10 })
        {
            var modules = Encode(version);
            var picture = WinDock.Views.QrPanel.Picture(modules, dpiScale);
            Assert.Equal(0, picture.PixelWidth % QrCode.Span(modules));
            Assert.Equal(96 * dpiScale, picture.DpiX, 3);
            Assert.InRange(picture.Width, 180, 220.001);
        }
    }

    [Fact]
    public void Format_information_is_one_of_the_standard_medium_level_codes()
    {
        var m = Encode(3);
        Assert.Contains(ReadFormat(m), KnownFormats);
    }

    static string Text(int bytes) => new(Enumerable.Range(0, bytes).Select(i => (char)('a' + i % 26)).ToArray());

    static bool[,] Encode(int version)
    {
        var modules = QrCode.Encode(Text(Capacity[version - 1]));
        Assert.NotNull(modules);
        return modules!;
    }

    static string Decode(bool[,] m)
    {
        var n = m.GetLength(0);
        var version = (n - 17) / 4;
        var format = ReadFormat(m) ^ 0x5412;
        Assert.Equal(0, Remainder(format, 0x537, 10));
        Assert.Equal(0, format >> 13);
        var mask = (format >> 10) & 7;

        var bits = ReadModules(m, FunctionMap(n, version), mask);
        var total = DataCodewords[version - 1] + EccCodewords[version - 1] * BlockCounts[version - 1];
        Assert.Equal(total * 8 + RemainderBits(version), bits.Count);
        var codewords = new byte[total];
        for (var i = 0; i < total * 8; i++)
            if (bits[i]) codewords[i / 8] |= (byte)(0x80 >> (i % 8));

        var message = Message(codewords, version);
        var length = Bits(message, 4, CountBits(version));
        Assert.Equal(0b0100, Bits(message, 0, 4));
        Assert.True(length <= Capacity[version - 1]);
        var text = new byte[length];
        for (var i = 0; i < length; i++) text[i] = (byte)Bits(message, 4 + CountBits(version) + 8 * i, 8);
        return Encoding.UTF8.GetString(text);
    }

    static byte[] Message(byte[] codewords, int version)
    {
        var blocks = BlockCounts[version - 1];
        var data = DataCodewords[version - 1];
        var ecc = EccCodewords[version - 1];
        var longs = data % blocks;
        var lengths = Enumerable.Range(0, blocks).Select(b => data / blocks + (b >= blocks - longs ? 1 : 0)).ToArray();
        var parts = lengths.Select(_ => new List<byte>()).ToArray();
        var pos = 0;
        for (var i = 0; i < lengths.Max(); i++)
            for (var b = 0; b < blocks; b++)
                if (i < lengths[b]) parts[b].Add(codewords[pos++]);
        for (var i = 0; i < ecc; i++)
            for (var b = 0; b < blocks; b++)
                parts[b].Add(codewords[pos++]);

        for (var b = 0; b < blocks; b++)
        {
            var block = parts[b].ToArray();
            var alpha = 1;
            for (var i = 0; i < ecc; i++)
            {
                Assert.Equal(0, Evaluate(block, alpha));
                alpha = Multiply(alpha, 2);
            }
        }
        return parts.SelectMany((p, b) => p.Take(lengths[b])).ToArray();
    }

    static List<bool> ReadModules(bool[,] m, bool[,] fn, int mask)
    {
        var n = m.GetLength(0);
        var bits = new List<bool>();
        for (var right = n - 1; right > 0; right -= 2)
        {
            if (right == 6) right--;
            var stripe = (n - 1 - right) / 2;
            for (var i = 0; i < n; i++)
            {
                var r = stripe % 2 == 0 ? n - 1 - i : i;
                foreach (var c in new[] { right, right - 1 })
                    if (!fn[r, c]) bits.Add(m[r, c] ^ MaskAt(mask, r, c));
            }
        }
        return bits;
    }

    static bool[,] FunctionMap(int n, int version)
    {
        var f = new bool[n, n];
        for (var r = 0; r < n; r++)
            for (var c = 0; c < n; c++)
                f[r, c] = (r < 9 && c < 9) || (r < 9 && c >= n - 8) || (r >= n - 8 && c < 9) || r == 6 || c == 6;
        if (version >= 7)
            for (var r = 0; r < 6; r++)
                for (var c = n - 11; c < n - 8; c++)
                {
                    f[r, c] = true;
                    f[c, r] = true;
                }
        var centers = Alignments[version - 1];
        for (var i = 0; i < centers.Length; i++)
            for (var j = 0; j < centers.Length; j++)
            {
                if ((i == 0 && j == 0) || (i == 0 && j == centers.Length - 1) || (i == centers.Length - 1 && j == 0)) continue;
                for (var dr = -2; dr <= 2; dr++)
                    for (var dc = -2; dc <= 2; dc++)
                        f[centers[i] + dr, centers[j] + dc] = true;
            }
        return f;
    }

    static int ReadFormat(bool[,] m)
    {
        var n = m.GetLength(0);
        var first = new[] { (8, 0), (8, 1), (8, 2), (8, 3), (8, 4), (8, 5), (8, 7), (8, 8), (7, 8), (5, 8), (4, 8), (3, 8), (2, 8), (1, 8), (0, 8) };
        var second = new[] { (n - 1, 8), (n - 2, 8), (n - 3, 8), (n - 4, 8), (n - 5, 8), (n - 6, 8), (n - 7, 8), (8, n - 8), (8, n - 7), (8, n - 6), (8, n - 5), (8, n - 4), (8, n - 3), (8, n - 2), (8, n - 1) };
        var a = first.Aggregate(0, (v, p) => (v << 1) | (m[p.Item1, p.Item2] ? 1 : 0));
        var b = second.Aggregate(0, (v, p) => (v << 1) | (m[p.Item1, p.Item2] ? 1 : 0));
        Assert.Equal(a, b);
        return a;
    }

    static int CountBits(int version) => version < 10 ? 8 : 16;

    static int RemainderBits(int version) => version is >= 2 and <= 6 ? 7 : 0;

    static int Bits(byte[] data, int offset, int count)
    {
        var value = 0;
        for (var i = 0; i < count; i++)
        {
            var k = offset + i;
            value = (value << 1) | ((data[k / 8] >> (7 - k % 8)) & 1);
        }
        return value;
    }

    static int Remainder(int value, int generator, int degree)
    {
        for (var i = 30; i >= degree; i--)
            if (((value >> i) & 1) == 1) value ^= generator << (i - degree);
        return value;
    }

    static bool MaskAt(int mask, int r, int c) => mask switch
    {
        0 => (r + c) % 2 == 0,
        1 => r % 2 == 0,
        2 => c % 3 == 0,
        3 => (r + c) % 3 == 0,
        4 => (r / 2 + c / 3) % 2 == 0,
        5 => r * c % 2 + r * c % 3 == 0,
        6 => (r * c % 2 + r * c % 3) % 2 == 0,
        _ => ((r + c) % 2 + r * c % 3) % 2 == 0,
    };

    static int Multiply(int a, int b)
    {
        var product = 0;
        while (b > 0)
        {
            if ((b & 1) == 1) product ^= a;
            a <<= 1;
            if (a > 255) a ^= 0x11D;
            b >>= 1;
        }
        return product;
    }

    static int Evaluate(byte[] block, int x)
    {
        var y = 0;
        foreach (var c in block) y = Multiply(y, x) ^ c;
        return y;
    }
}
