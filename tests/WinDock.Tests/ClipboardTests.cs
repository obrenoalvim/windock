using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

public class ClipboardTests
{
    static ClipboardWidget Widget(ClipHistory history, string? text = null) =>
        new("clip", new WidgetSpec { Kind = WidgetSpec.Clipboard, Text = text }, history);

    [Fact]
    public void Pins_are_saved_in_spec_text_and_read_back_before_the_recent_ones()
    {
        var spec = new WidgetSpec { Kind = WidgetSpec.Clipboard };
        var history = new ClipHistory();
        var clip = new ClipboardWidget("clip", spec, history);
        history.Add("recente");
        history.Add("fixado");
        Assert.True(clip.SetPinned("fixado", true));
        Assert.Equal(["fixado"], clip.Pins);
        Assert.Equal(["recente"], clip.Recent);
        Assert.Equal(["fixado"], Widget(history, spec.Text).Pins);
        Assert.True(clip.SetPinned("fixado", false));
        Assert.Null(spec.Text);
    }

    [Fact]
    public void Ten_pins_fit_and_the_eleventh_does_not()
    {
        var clip = Widget(new ClipHistory());
        for (var i = 0; i < ClipboardWidget.MaxPins; i++) Assert.True(clip.SetPinned($"t{i}", true));
        Assert.False(clip.SetPinned("t10", true));
        Assert.Equal(ClipboardWidget.MaxPins, clip.Pins.Count);
    }

    [Fact]
    public void A_pin_longer_than_the_snippet_limit_is_refused()
    {
        var clip = Widget(new ClipHistory());
        Assert.False(clip.SetPinned(new string('a', SnippetsWidget.MaxText + 1), true));
        Assert.True(clip.SetPinned(new string('a', SnippetsWidget.MaxText), true));
    }

    [Theory]
    [InlineData("[{\"text\":")]
    [InlineData("nao e json")]
    [InlineData("[{\"text\":null}]")]
    [InlineData(null)]
    public void Invalid_spec_text_reads_as_no_pins(string? text) => Assert.Empty(Widget(new ClipHistory(), text).Pins);

    [Fact]
    public void Clear_keeps_the_pins()
    {
        var history = new ClipHistory();
        var clip = Widget(history);
        history.Add("a");
        history.Add("b");
        clip.SetPinned("a", true);
        clip.Clear();
        Assert.Equal(["a"], clip.Pins);
        Assert.Empty(clip.Recent);
    }

    [Fact]
    public void Forget_drops_the_pin_and_the_recent_copy()
    {
        var history = new ClipHistory();
        var clip = Widget(history);
        history.Add("a");
        history.Add("b");
        clip.SetPinned("a", true);
        clip.Forget("a");
        Assert.Empty(clip.Pins);
        Assert.Equal(["b"], history.Items);
    }
}
