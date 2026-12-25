using System.Text;
using WinDock.Services;

namespace WinDock.Tests;

public class SiteDropTests
{
    [Theory]
    [InlineData("https://example.com/a?b=1")]
    [InlineData("http://example.com")]
    public void Accepts_absolute_web_addresses(string url)
    {
        Assert.NotNull(SiteDrop.Pin(url, null));
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("file:///C:/x.html")]
    [InlineData("steam://rungameid/1")]
    [InlineData("example.com")]
    [InlineData("")]
    [InlineData(null)]
    public void Refuses_other_schemes_relative_and_empty_addresses(string? url)
    {
        Assert.Null(SiteDrop.Pin(url, "Title"));
    }

    [Fact]
    public void Name_is_the_trimmed_title_cut_to_60_characters()
    {
        var item = SiteDrop.Pin("https://example.com", "  " + new string('a', 70) + "  ");

        Assert.Equal(new string('a', 60), item!.Name);
    }

    [Fact]
    public void A_cut_name_never_splits_an_emoji()
    {
        var item = SiteDrop.Pin("https://example.com", new string('a', 59) + "\U0001F600b");

        Assert.Equal(new string('a', 59), item!.Name);
    }

    [Fact]
    public void Without_title_the_name_is_the_host_without_www()
    {
        Assert.Equal("example.com", SiteDrop.Pin("https://www.example.com/page", null)!.Name);
        Assert.Equal("example.org", SiteDrop.Pin("https://example.org/page", "  ")!.Name);
    }

    [Fact]
    public void A_site_is_a_uri_launcher_that_opens_the_address()
    {
        var item = SiteDrop.Pin("https://example.com/a", "Example")!;

        Assert.True(item.IsUriLauncher);
        Assert.Equal("https://example.com/a", item.Args);
    }

    [Fact]
    public void Same_address_gets_the_same_app_id_and_another_gets_another()
    {
        var first = SiteDrop.Pin("https://example.com/a", null)!;
        var again = SiteDrop.Pin("https://example.com/a", "Other title")!;
        var other = SiteDrop.Pin("https://example.com/b", null)!;

        Assert.StartsWith("WinDock.Site.", first.AppId);
        Assert.Equal(first.AppId, again.AppId);
        Assert.NotEqual(first.AppId, other.AppId);
    }

    [Fact]
    public void Reads_the_address_from_the_utf16_url_format()
    {
        var item = SiteDrop.FromFormats(Formats(("UniformResourceLocatorW", Utf16("https://example.com/x\0"))));

        Assert.Equal("https://example.com/x", item!.Args);
        Assert.Equal("example.com", item.Name);
    }

    [Fact]
    public void Reads_the_title_from_the_second_line_of_the_moz_url_format()
    {
        var item = SiteDrop.FromFormats(Formats(
            ("text/x-moz-url", Utf16("https://example.com/x\nPágina de teste")),
            ("UnicodeText", Utf16("https://example.com/x"))));

        Assert.Equal("Página de teste", item!.Name);
    }

    [Fact]
    public void Reads_the_title_from_the_file_group_name_without_url_extension()
    {
        var item = SiteDrop.FromFormats(Formats(
            ("UniformResourceLocatorW", Utf16("https://example.com/x\0")),
            ("FileGroupDescriptorW", FileGroup("Título da página.url"))));

        Assert.Equal("Título da página", item!.Name);
    }

    [Fact]
    public void Falls_back_to_unicode_text_when_the_url_format_is_not_an_address()
    {
        var item = SiteDrop.FromFormats(Formats(
            ("UniformResourceLocatorW", Utf16("file:///C:/x.html\0")),
            ("UnicodeText", Utf16("https://example.com/y"))));

        Assert.Equal("https://example.com/y", item!.Args);
    }

    [Fact]
    public void Plain_text_that_is_not_an_address_is_not_a_site()
    {
        Assert.Null(SiteDrop.FromFormats(Formats(("UnicodeText", Utf16("uma nota qualquer")))));
    }

    [Theory]
    [InlineData("https://example.com/p veja isto")]
    [InlineData("https://example.com/p\r\nhttps://example.com/q")]
    [InlineData("https://example.com/p\nmais texto")]
    public void Text_that_only_starts_with_an_address_is_not_a_site(string text)
    {
        Assert.Null(SiteDrop.FromFormats(Formats(("UnicodeText", Utf16(text)))));
    }

    [Fact]
    public void A_site_without_icon_has_no_shell_icon()
    {
        Assert.Null(ShellIcons.ForPin(SiteDrop.Pin("https://example.com", null)!));
    }

    [Fact]
    public void A_dragged_file_stays_a_file_even_when_it_carries_an_address()
    {
        Assert.Null(SiteDrop.FromDrop(Drag(Path.Combine(Path.GetTempPath(), "photo.png"))));
        Assert.Null(SiteDrop.FromDrop(Drag(@"C:\Links\page.url")));
        Assert.NotNull(SiteDrop.FromDrop(Drag(Path.Combine(Path.GetTempPath(), "page.url"))));
        Assert.NotNull(SiteDrop.FromDrop(Drag()));
    }

    static System.Windows.DataObject Drag(params string[] files)
    {
        var data = new System.Windows.DataObject();
        data.SetData("UniformResourceLocatorW", new MemoryStream(Utf16("https://example.com/x\0")));
        if (files.Length > 0) data.SetData(System.Windows.DataFormats.FileDrop, files);
        return data;
    }

    static Func<string, byte[]?> Formats(params (string Format, byte[] Bytes)[] formats)
    {
        var map = formats.ToDictionary(f => f.Format, f => f.Bytes);
        return name => map.GetValueOrDefault(name);
    }

    static byte[] Utf16(string text) => Encoding.Unicode.GetBytes(text);

    static byte[] FileGroup(string name)
    {
        var descriptor = new byte[4 + 592];
        BitConverter.GetBytes(1u).CopyTo(descriptor, 0);
        Utf16(name).CopyTo(descriptor, 4 + 72);
        return descriptor;
    }
}
