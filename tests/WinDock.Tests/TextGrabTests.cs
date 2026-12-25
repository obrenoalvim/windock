using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;
using Drawing = System.Drawing;

namespace WinDock.Tests;

[Collection("Language")]
public class TextGrabTests
{
    static readonly Drawing.Rectangle Monitor = new(-1920, -300, 1920, 1080);

    [Fact]
    public void Lines_break_and_words_get_a_space() =>
        Assert.Equal("Olá mundo\nfim", TextGrab.Join([["Olá", "mundo"], [], ["fim"]], true));

    [Fact]
    public void Languages_without_spaces_get_no_extra_space()
    {
        Assert.Equal("日本語\n中文", TextGrab.Join([["日本", "語"], ["中", "文"]], false));
        Assert.True(TextGrab.Spaced("pt-BR"));
        Assert.False(TextGrab.Spaced("ja"));
        Assert.False(TextGrab.Spaced("zh-Hans-CN"));
    }

    [Theory]
    [InlineData(-1900, -200, -1800, -100)]
    [InlineData(-1800, -100, -1900, -200)]
    [InlineData(-1900, -100, -1800, -200)]
    [InlineData(-1800, -200, -1900, -100)]
    public void A_drag_in_any_direction_gives_the_same_area(int x1, int y1, int x2, int y2) =>
        Assert.Equal(new Drawing.Rectangle(20, 100, 100, 100), TextGrab.Area(Monitor, new(x1, y1), new(x2, y2)));

    [Fact]
    public void The_area_stays_inside_the_monitor() =>
        Assert.Equal(new Drawing.Rectangle(0, 0, 1920, 1080), TextGrab.Area(Monitor, new(-5000, -5000), new(5000, 5000)));

    [Theory]
    [InlineData(7, 100, false)]
    [InlineData(100, 7, false)]
    [InlineData(8, 8, true)]
    public void Areas_under_8_pixels_on_a_side_cancel(int width, int height, bool large) =>
        Assert.Equal(large, TextGrab.Large(new(0, 0, width, height)));

    [Fact]
    public void Small_areas_double_and_big_ones_shrink_to_the_engine_limit()
    {
        Assert.Equal(new Drawing.Size(200, 100), TextGrab.Resized(new(100, 50), 2600));
        Assert.Equal(new Drawing.Size(2600, 1300), TextGrab.Resized(new(2000, 1000), 2600));
        Assert.Equal(new Drawing.Size(2600, 520), TextGrab.Resized(new(5000, 1000), 2600));
    }

    [Fact]
    public void The_notice_shows_the_start_of_the_first_line()
    {
        Assert.Equal("um", TextGrab.Preview("um\ndois"));
        Assert.Equal(new string('a', 40) + "…", TextGrab.Preview(new string('a', 50)));
        Assert.Equal(new string('a', 39) + "…", TextGrab.Preview(new string('a', 39) + "😀fim"));
    }

    [Fact]
    public void Read_text_is_copied_and_remembered_but_not_saved()
    {
        var (widget, history, copied, messages) = Widget(new ScreenRead("Olá"));
        widget.Capture(new Drawing.Bitmap(10, 10));
        Assert.Equal(new[] { "Olá" }, copied);
        Assert.Equal(new[] { "Olá" }, history.Items);
        Assert.Equal(Loc.F("textGrabCopied", "Olá"), Assert.Single(messages));
        Assert.Null(widget.Spec.Text);
    }

    [Theory]
    [InlineData(true, "textGrabNone")]
    [InlineData(false, "textGrabNoLanguage")]
    public void Nothing_read_leaves_the_clipboard_alone(bool language, string message)
    {
        var (widget, history, copied, messages) = Widget(new ScreenRead("", language));
        widget.Capture(new Drawing.Bitmap(10, 10));
        Assert.Empty(copied);
        Assert.Empty(history.Items);
        Assert.Equal(Loc.T(message), Assert.Single(messages));
    }

    [Fact]
    public void A_failed_read_is_reported_instead_of_closing_the_dock()
    {
        var messages = new List<string>();
        var widget = new TextGrabWidget("grab", new WidgetSpec { Kind = WidgetSpec.TextGrab }, new TextGrabHistory(), _ => Task.FromException<ScreenRead>(new InvalidOperationException()), _ => true);
        widget.Confirmed += messages.Add;
        widget.Capture(new Drawing.Bitmap(10, 10));
        Assert.Equal(Loc.T("textGrabFailed"), Assert.Single(messages));
    }

    [Fact]
    public void Reads_in_the_app_language_when_windows_has_it()
    {
        Assert.Equal("pt-BR", TextGrab.Preferred(["en-US", "pt-BR"], "pt"));
        Assert.Null(TextGrab.Preferred(["en-US"], "pt"));
    }

    [Fact]
    public void A_busy_clipboard_is_reported_and_the_text_is_kept()
    {
        var (widget, history, _, messages) = Widget(new ScreenRead("Olá"), busy: true);
        widget.Capture(new Drawing.Bitmap(10, 10));
        Assert.Equal(Loc.T("colorCopyBusy"), Assert.Single(messages));
        Assert.Equal(new[] { "Olá" }, history.Items);
    }

    [Fact]
    public void The_list_keeps_the_last_five_texts_without_repeats()
    {
        var history = new TextGrabHistory();
        foreach (var i in Enumerable.Range(1, 7)) history.Add($"t{i}");
        history.Add("t4");
        Assert.Equal(new[] { "t4", "t7", "t6", "t5", "t3" }, history.Items);
        history.Clear();
        Assert.Empty(history.Items);
    }

    [Fact]
    public async Task A_read_that_finishes_after_a_newer_one_does_not_overwrite_the_clipboard()
    {
        var first = new TaskCompletionSource<ScreenRead>();
        var second = new TaskCompletionSource<ScreenRead>();
        var reads = new Queue<Task<ScreenRead>>(new[] { first.Task, second.Task });
        var history = new TextGrabHistory();
        var copied = new List<string>();
        var widget = new TextGrabWidget("grab", new WidgetSpec { Kind = WidgetSpec.TextGrab }, history, _ => reads.Dequeue(), text =>
        {
            copied.Add(text);
            return true;
        });
        var older = widget.Capture(new Drawing.Bitmap(10, 10));
        var newer = widget.Capture(new Drawing.Bitmap(10, 10));
        second.SetResult(new ScreenRead("novo"));
        await newer;
        first.SetResult(new ScreenRead("velho"));
        await older;
        Assert.Equal(new[] { "novo" }, copied);
        Assert.Equal(new[] { "velho", "novo" }, history.Items);
    }

    [Fact]
    public void A_failed_capture_disposes_every_bitmap_and_reports_every_time()
    {
        var bitmaps = new List<Drawing.Bitmap>();
        var failures = 0;
        void Open() => WinDock.Views.TextGrabWindow.Open(
            _ => Assert.Fail("picked"),
            () => failures++,
            (bitmap, monitor) =>
            {
                bitmaps.Add(bitmap);
                if (monitor.X > 0) throw new System.ComponentModel.Win32Exception();
            },
            [new(0, 0, 20, 20), new(20, 0, 20, 20)]);

        Open();
        Open();

        Assert.Equal(2, failures);
        Assert.Equal(4, bitmaps.Count);
        Assert.All(bitmaps, bitmap => Assert.Throws<ArgumentException>(() => bitmap.Width));
    }

    static (TextGrabWidget, TextGrabHistory, List<string>, List<string>) Widget(ScreenRead read, bool busy = false)
    {
        var history = new TextGrabHistory();
        var copied = new List<string>();
        var messages = new List<string>();
        var widget = new TextGrabWidget("grab", new WidgetSpec { Kind = WidgetSpec.TextGrab }, history, _ => Task.FromResult(read), text =>
        {
            if (!busy) copied.Add(text);
            return !busy;
        });
        widget.Confirmed += messages.Add;
        return (widget, history, copied, messages);
    }
}
