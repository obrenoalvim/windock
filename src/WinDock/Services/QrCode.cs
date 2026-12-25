using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace WinDock.Services;

public static class QrCode
{
    public const int Quiet = 4;
    const int MaxVersion = 10;

    static readonly int[] DataCodewords = [16, 28, 44, 64, 86, 108, 124, 154, 182, 216];
    static readonly int[] EccCodewords = [10, 16, 26, 18, 24, 16, 18, 22, 22, 26];
    static readonly int[] BlockCounts = [1, 1, 1, 2, 2, 4, 4, 4, 5, 5];
    static readonly int[][] Alignments =
    [
        [], [6, 18], [6, 22], [6, 26], [6, 30], [6, 34], [6, 22, 38], [6, 24, 42], [6, 26, 46], [6, 28, 50]
    ];
    static readonly bool[] FinderRun = [true, false, true, true, true, false, true];
    static readonly int[] Exp = new int[512];
    static readonly int[] Log = new int[256];

    static QrCode()
    {
        var x = 1;
        for (var i = 0; i < 255; i++)
        {
            Exp[i] = x;
            Log[x] = i;
            x <<= 1;
            if (x > 255) x ^= 0x11D;
        }
        for (var i = 255; i < 512; i++) Exp[i] = Exp[i - 255];
    }

    public static bool[,]? Encode(string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        if (bytes.Length == 0 || bytes.Length > Capacity(MaxVersion)) return null;
        var version = Enumerable.Range(1, MaxVersion).First(v => bytes.Length <= Capacity(v));
        var (modules, reserved) = Skeleton(version);
        Place(modules, reserved, Interleave(Payload(bytes, version), version));
        return Enumerable.Range(0, 8).Select(mask => Masked(modules, reserved, mask)).MinBy(Penalty)!;
    }

    public static int Span(bool[,] modules) => modules.GetLength(0) + 2 * Quiet;

    public static BitmapSource Render(bool[,] modules, int scale, double dpi = 96)
    {
        var side = Span(modules) * scale;
        var pixels = new byte[side * side * 4];
        Array.Fill(pixels, (byte)0xFF);
        for (var r = 0; r < modules.GetLength(0); r++)
            for (var c = 0; c < modules.GetLength(1); c++)
            {
                if (!modules[r, c]) continue;
                for (var y = 0; y < scale; y++)
                    for (var x = 0; x < scale; x++)
                    {
                        var at = (((r + Quiet) * scale + y) * side + (c + Quiet) * scale + x) * 4;
                        pixels[at] = pixels[at + 1] = pixels[at + 2] = 0;
                    }
            }
        var bitmap = BitmapSource.Create(side, side, dpi, dpi, PixelFormats.Bgr32, null, pixels, side * 4);
        bitmap.Freeze();
        return bitmap;
    }

    static int CountBits(int version) => version < 10 ? 8 : 16;

    static int Capacity(int version) => (DataCodewords[version - 1] * 8 - 4 - CountBits(version)) / 8;

    static (bool[,] Modules, bool[,] Reserved) Skeleton(int version)
    {
        var n = 17 + 4 * version;
        var modules = new bool[n, n];
        var reserved = new bool[n, n];
        void Draw(int r, int c, bool dark)
        {
            modules[r, c] = dark;
            reserved[r, c] = true;
        }

        for (var i = 8; i < n - 8; i++)
        {
            Draw(6, i, i % 2 == 0);
            Draw(i, 6, i % 2 == 0);
        }

        foreach (var (top, left) in new[] { (0, 0), (0, n - 7), (n - 7, 0) })
            for (var dr = -1; dr <= 7; dr++)
                for (var dc = -1; dc <= 7; dc++)
                {
                    var r = top + dr;
                    var c = left + dc;
                    if (r < 0 || r >= n || c < 0 || c >= n) continue;
                    var inside = dr >= 0 && dr <= 6 && dc >= 0 && dc <= 6;
                    Draw(r, c, inside && Math.Max(Math.Abs(dr - 3), Math.Abs(dc - 3)) != 2);
                }

        var centers = Alignments[version - 1];
        for (var i = 0; i < centers.Length; i++)
            for (var j = 0; j < centers.Length; j++)
            {
                if ((i == 0 && j == 0) || (i == 0 && j == centers.Length - 1) || (i == centers.Length - 1 && j == 0)) continue;
                for (var dr = -2; dr <= 2; dr++)
                    for (var dc = -2; dc <= 2; dc++)
                        Draw(centers[i] + dr, centers[j] + dc, Math.Max(Math.Abs(dr), Math.Abs(dc)) != 1);
            }

        if (version >= 7)
        {
            var bits = VersionBits(version);
            for (var i = 0; i < 18; i++)
            {
                var dark = ((bits >> i) & 1) == 1;
                Draw(n - 11 + i % 3, i / 3, dark);
                Draw(i / 3, n - 11 + i % 3, dark);
            }
        }

        foreach (var (r, c) in FormatCells(n)) reserved[r, c] = true;
        Draw(n - 8, 8, true);
        return (modules, reserved);
    }

    static (int Row, int Col)[] FormatCells(int n) =>
    [
        .. Enumerable.Range(0, 15).Select(i => i switch { < 6 => (i, 8), 6 => (7, 8), 7 => (8, 8), 8 => (8, 7), _ => (8, 14 - i) }),
        .. Enumerable.Range(0, 15).Select(i => i < 8 ? (8, n - 1 - i) : (n - 15 + i, 8))
    ];

    static void Place(bool[,] modules, bool[,] reserved, byte[] codewords)
    {
        var n = modules.GetLength(0);
        var bit = 0;
        for (var right = n - 1; right >= 1; right -= 2)
        {
            if (right == 6) right = 5;
            for (var vert = 0; vert < n; vert++)
                for (var j = 0; j < 2; j++)
                {
                    var c = right - j;
                    var upward = ((right + 1) & 2) == 0;
                    var r = upward ? n - 1 - vert : vert;
                    if (reserved[r, c] || bit >= codewords.Length * 8) continue;
                    modules[r, c] = ((codewords[bit / 8] >> (7 - bit % 8)) & 1) == 1;
                    bit++;
                }
        }
    }

    static bool[,] Masked(bool[,] data, bool[,] reserved, int mask)
    {
        var n = data.GetLength(0);
        var modules = (bool[,])data.Clone();
        for (var r = 0; r < n; r++)
            for (var c = 0; c < n; c++)
                if (!reserved[r, c] && MaskAt(mask, r, c)) modules[r, c] = !modules[r, c];
        DrawFormat(modules, FormatBits(mask));
        return modules;
    }

    static void DrawFormat(bool[,] modules, int bits)
    {
        var cells = FormatCells(modules.GetLength(0));
        for (var i = 0; i < cells.Length; i++)
            modules[cells[i].Row, cells[i].Col] = ((bits >> (i % 15)) & 1) == 1;
    }

    static int FormatBits(int mask)
    {
        var rem = mask;
        for (var i = 0; i < 10; i++) rem = (rem << 1) ^ ((rem >> 9) * 0x537);
        return ((mask << 10) | rem) ^ 0x5412;
    }

    static int VersionBits(int version)
    {
        var rem = version;
        for (var i = 0; i < 12; i++) rem = (rem << 1) ^ ((rem >> 11) * 0x1F25);
        return (version << 12) | rem;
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

    static byte[] Payload(byte[] bytes, int version)
    {
        var bits = new List<bool>();
        Put(bits, 0b0100, 4);
        Put(bits, bytes.Length, CountBits(version));
        foreach (var b in bytes) Put(bits, b, 8);
        Put(bits, 0, Math.Min(4, DataCodewords[version - 1] * 8 - bits.Count));
        var data = new byte[DataCodewords[version - 1]];
        for (var i = 0; i < bits.Count; i++)
            if (bits[i]) data[i / 8] |= (byte)(0x80 >> (i % 8));
        var used = (bits.Count + 7) / 8;
        for (var k = used; k < data.Length; k++)
            data[k] = (byte)((k - used) % 2 == 0 ? 0xEC : 0x11);
        return data;
    }

    static void Put(List<bool> bits, int value, int count)
    {
        for (var i = count - 1; i >= 0; i--) bits.Add(((value >> i) & 1) == 1);
    }

    static byte[] Interleave(byte[] data, int version)
    {
        var blocks = BlockCounts[version - 1];
        var shortLength = data.Length / blocks;
        var longs = data.Length % blocks;
        var parts = new List<byte[]>();
        var offset = 0;
        for (var b = 0; b < blocks; b++)
        {
            var length = shortLength + (b >= blocks - longs ? 1 : 0);
            parts.Add(data[offset..(offset + length)]);
            offset += length;
        }

        var divisor = Divisor(EccCodewords[version - 1]);
        var ecc = parts.Select(p => Remainder(p, divisor)).ToList();
        var result = new List<byte>();
        for (var i = 0; i < parts.Max(p => p.Length); i++)
            foreach (var p in parts)
                if (i < p.Length) result.Add(p[i]);
        for (var i = 0; i < divisor.Length; i++)
            foreach (var e in ecc) result.Add((byte)e[i]);
        return result.ToArray();
    }

    static int Mul(int a, int b) => a == 0 || b == 0 ? 0 : Exp[Log[a] + Log[b]];

    static int[] Divisor(int degree)
    {
        var result = new int[degree];
        result[degree - 1] = 1;
        var root = 1;
        for (var i = 0; i < degree; i++)
        {
            for (var j = 0; j < degree; j++)
            {
                result[j] = Mul(result[j], root);
                if (j + 1 < degree) result[j] ^= result[j + 1];
            }
            root = Mul(root, 2);
        }
        return result;
    }

    static int[] Remainder(byte[] data, int[] divisor)
    {
        var result = new int[divisor.Length];
        foreach (var b in data)
        {
            var factor = b ^ result[0];
            Array.Copy(result, 1, result, 0, result.Length - 1);
            result[^1] = 0;
            for (var i = 0; i < divisor.Length; i++) result[i] ^= Mul(divisor[i], factor);
        }
        return result;
    }

    static int Penalty(bool[,] m) =>
        Lines(m).Sum(line => RunScore(line) + FinderScore(line)) + BlockScore(m) + BalanceScore(m);

    static IEnumerable<bool[]> Lines(bool[,] m)
    {
        var n = m.GetLength(0);
        for (var a = 0; a < n; a++)
        {
            yield return Enumerable.Range(0, n).Select(i => m[a, i]).ToArray();
            yield return Enumerable.Range(0, n).Select(i => m[i, a]).ToArray();
        }
    }

    static int RunScore(bool[] line)
    {
        var score = 0;
        var run = 1;
        for (var i = 1; i <= line.Length; i++)
        {
            if (i < line.Length && line[i] == line[i - 1])
            {
                run++;
                continue;
            }
            if (run >= 5) score += run - 2;
            run = 1;
        }
        return score;
    }

    static int FinderScore(bool[] line)
    {
        var score = 0;
        for (var i = 0; i + 7 <= line.Length; i++)
        {
            if (!line.Skip(i).Take(7).SequenceEqual(FinderRun)) continue;
            if (i >= 4 && Light(line, i - 4)) score += 40;
            if (i + 11 <= line.Length && Light(line, i + 7)) score += 40;
        }
        return score;
    }

    static bool Light(bool[] line, int start) => line.Skip(start).Take(4).All(b => !b);

    static int BlockScore(bool[,] m)
    {
        var n = m.GetLength(0);
        var score = 0;
        for (var r = 0; r < n - 1; r++)
            for (var c = 0; c < n - 1; c++)
            {
                var v = m[r, c];
                if (v == m[r, c + 1] && v == m[r + 1, c] && v == m[r + 1, c + 1]) score += 3;
            }
        return score;
    }

    static int BalanceScore(bool[,] m)
    {
        var total = m.Length;
        var dark = m.Cast<bool>().Count(b => b);
        return 10 * (Math.Abs(dark * 20 - total * 10) / total);
    }
}
