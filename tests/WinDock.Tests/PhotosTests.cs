using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WinDock.Services;

namespace WinDock.Tests;

public sealed class PhotosTests : IDisposable
{
    readonly string dir = Path.Combine(Path.GetTempPath(), "windock-photos-" + Guid.NewGuid().ToString("N"));

    public PhotosTests() => Directory.CreateDirectory(dir);

    public void Dispose() => Directory.Delete(dir, true);

    string Touch(string relative)
    {
        var path = Path.Combine(dir, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, []);
        return path;
    }

    string Picture(string name, int width, int height, bool jpeg, ushort? orientation = null)
    {
        var path = Path.Combine(dir, name);
        var pixels = new WriteableBitmap(width, height, 96, 96, PixelFormats.Bgr32, null);
        BitmapEncoder encoder = jpeg ? new JpegBitmapEncoder() : new PngBitmapEncoder();
        BitmapMetadata? metadata = null;
        if (orientation is { } value)
        {
            metadata = new BitmapMetadata("jpg");
            metadata.SetQuery("/app1/ifd/{ushort=274}", value);
        }
        encoder.Frames.Add(BitmapFrame.Create(pixels, null, metadata, null));
        using var stream = File.Create(path);
        encoder.Save(stream);
        return path;
    }

    [Fact]
    public void Files_walks_three_levels_and_skips_hidden_and_other_files()
    {
        var folder = Path.Combine(dir, "fotos");
        Touch("fotos/a.jpg");
        Touch("fotos/b.txt");
        Touch("fotos/c.PNG");
        File.SetAttributes(Touch("fotos/oculto.jpg"), FileAttributes.Hidden);
        Touch("fotos/n1/d.webp");
        Touch("fotos/n1/n2/n3/e.gif");
        Touch("fotos/n1/n2/n3/n4/f.bmp");
        Touch("fotos/pasta oculta/g.jpg");
        new DirectoryInfo(Path.Combine(folder, "pasta oculta")).Attributes |= FileAttributes.Hidden;

        var names = Photos.Files(folder).Select(p => Path.GetFileName(p)).Order();

        Assert.Equal(new[] { "a.jpg", "c.PNG", "d.webp", "e.gif" }, names);
    }

    [Fact]
    public void Files_stops_at_the_limit()
    {
        var folder = Path.Combine(dir, "muitas");
        Directory.CreateDirectory(folder);
        for (var i = 0; i <= Photos.MaxFiles; i++) File.WriteAllBytes(Path.Combine(folder, $"f{i}.jpg"), []);

        Assert.Equal(Photos.MaxFiles, Photos.Files(folder).Count);
    }

    [Fact]
    public void Files_is_empty_for_an_empty_or_missing_folder()
    {
        Directory.CreateDirectory(Path.Combine(dir, "vazia"));

        Assert.Empty(Photos.Files(Path.Combine(dir, "vazia")));
        Assert.Empty(Photos.Files(Path.Combine(dir, "sumiu")));
    }

    [Theory]
    [InlineData(FileAttributes.Hidden)]
    [InlineData(FileAttributes.Offline)]
    [InlineData((FileAttributes)0x40000)]
    [InlineData((FileAttributes)0x400000)]
    public void Skipped_covers_hidden_and_cloud_only_files(FileAttributes attributes)
    {
        Assert.True(Photos.Skipped(attributes));
    }

    [Theory]
    [InlineData(FileAttributes.Normal)]
    [InlineData(FileAttributes.Archive)]
    [InlineData(FileAttributes.ReparsePoint)]
    public void Skipped_keeps_ordinary_files(FileAttributes attributes)
    {
        Assert.False(Photos.Skipped(attributes));
    }

    [Theory]
    [InlineData("foto.JPG", true)]
    [InlineData("foto.jpeg", true)]
    [InlineData("animacao.gif", true)]
    [InlineData("icone.ico", false)]
    [InlineData("nota.txt", false)]
    [InlineData("video.mp4", false)]
    public void Wanted_accepts_only_the_supported_image_formats(string name, bool expected)
    {
        Assert.Equal(expected, Photos.Wanted(name));
    }

    [Fact]
    public void Deck_shows_every_photo_once_per_pass_and_never_repeats_across_passes()
    {
        string[] files = ["a", "b", "c", "d"];
        var deck = new PhotoDeck(files, new Random(7));
        var last = "";
        for (var pass = 0; pass < 5; pass++)
        {
            var seen = Enumerable.Range(0, files.Length).Select(_ => deck.Next()!).ToList();
            Assert.Equal(files.Order(), seen.Order());
            Assert.NotEqual(last, seen[0]);
            last = seen[^1];
        }
    }

    [Fact]
    public void Deck_refill_after_a_pass_brings_new_photos_without_repeating_the_last_one()
    {
        for (var seed = 0; seed < 50; seed++)
        {
            var deck = new PhotoDeck(["a", "b"], new Random(seed));
            deck.Next();
            Assert.False(deck.PassDone);
            var last = deck.Next();
            Assert.True(deck.PassDone);

            deck.Refill(["a", "b", "c"]);
            var seen = Enumerable.Range(0, 3).Select(_ => deck.Next()!).ToList();

            Assert.NotEqual(last, seen[0]);
            Assert.Equal(new[] { "a", "b", "c" }, seen.Order());
        }
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 5)]
    [InlineData(2, 15)]
    [InlineData(3, 30)]
    [InlineData(4, 60)]
    public void The_photo_turns_only_when_the_chosen_period_has_passed(int choice, int minutes)
    {
        var shownAt = new DateTime(2026, 12, 1, 10, 0, 0);

        Assert.Equal(shownAt.AddMinutes(minutes), Photos.NextTurn(shownAt, choice));
        Assert.False(Photos.Due(shownAt.AddMinutes(minutes).AddSeconds(-1), shownAt, choice));
        Assert.True(Photos.Due(shownAt.AddMinutes(minutes), shownAt, choice));
    }

    [Fact]
    public void A_widget_that_never_showed_a_photo_is_due_at_once()
    {
        Assert.True(Photos.Due(new DateTime(2026, 12, 1), default, 4));
    }

    [Fact]
    public void Deck_previous_goes_back_and_wraps_to_the_end()
    {
        var deck = new PhotoDeck(["a", "b", "c"], new Random(1));
        var first = deck.Next();
        var second = deck.Next();
        var third = new[] { "a", "b", "c" }.Except(new[] { first!, second! }).Single();

        Assert.Equal(first, deck.Previous());
        Assert.Equal(third, deck.Previous());
    }

    [Fact]
    public void Deck_with_no_photos_returns_nothing_and_with_one_repeats_it()
    {
        var empty = new PhotoDeck([], new Random(1));
        Assert.Null(empty.Next());
        Assert.Null(empty.Previous());

        var single = new PhotoDeck(["only"], new Random(1));
        Assert.Equal("only", single.Next());
        Assert.Equal("only", single.Next());
    }

    [Theory]
    [InlineData(1, false, 0)]
    [InlineData(2, true, 0)]
    [InlineData(3, false, 180)]
    [InlineData(4, true, 180)]
    [InlineData(5, true, 270)]
    [InlineData(6, false, 90)]
    [InlineData(7, true, 90)]
    [InlineData(8, false, 270)]
    public void Turn_follows_the_exif_orientation(int orientation, bool flip, int angle)
    {
        Assert.Equal((flip, angle), Photos.Turn(orientation));
    }

    [Fact]
    public void Load_reads_bmp_and_gif_that_carry_no_orientation()
    {
        foreach (var (name, encoder) in new (string, BitmapEncoder)[] { ("a.bmp", new BmpBitmapEncoder()), ("b.gif", new GifBitmapEncoder()) })
        {
            var path = Path.Combine(dir, name);
            encoder.Frames.Add(BitmapFrame.Create(new WriteableBitmap(20, 10, 96, 96, PixelFormats.Bgr32, null)));
            using (var stream = File.Create(path)) encoder.Save(stream);

            var image = Photos.Load(path);

            Assert.NotNull(image);
            Assert.Equal((20, 10), (image.PixelWidth, image.PixelHeight));
        }
    }

    [Fact]
    public void Load_returns_null_for_a_missing_or_broken_file()
    {
        var broken = Path.Combine(dir, "quebrada.jpg");
        File.WriteAllText(broken, "isto não é uma imagem");

        Assert.Null(Photos.Load(Path.Combine(dir, "sumiu.jpg")));
        Assert.Null(Photos.Load(broken));
    }

    [Fact]
    public void Load_decodes_the_long_side_at_most_400_pixels_and_releases_the_file()
    {
        var path = Picture("larga.png", 800, 200, jpeg: false);

        var image = Photos.Load(path);

        Assert.NotNull(image);
        Assert.Equal(400, image.PixelWidth);
        Assert.Equal(100, image.PixelHeight);
        File.Delete(path);
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void Load_turns_a_jpeg_by_its_exif_orientation()
    {
        var rotated = Photos.Load(Picture("girada.jpg", 40, 20, jpeg: true, orientation: 6));
        var plain = Photos.Load(Picture("direta.jpg", 40, 20, jpeg: true, orientation: 1));

        Assert.NotNull(rotated);
        Assert.Equal((20, 40), (rotated.PixelWidth, rotated.PixelHeight));
        Assert.NotNull(plain);
        Assert.Equal((40, 20), (plain.PixelWidth, plain.PixelHeight));
    }
}
