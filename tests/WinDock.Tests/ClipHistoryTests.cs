using WinDock.Services;

namespace WinDock.Tests;

public class ClipHistoryTests
{
    const string DataFormatsText = "UnicodeText";

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \t\r\n")]
    public void Ignores_empty_or_blank_text(string? text)
    {
        var history = new ClipHistory();
        history.Add(text);
        Assert.Empty(history.Items);
    }

    [Fact]
    public void Ignores_text_longer_than_the_limit_and_keeps_the_limit_itself()
    {
        var history = new ClipHistory();
        history.Add(new string('a', ClipHistory.MaxLength + 1));
        Assert.Empty(history.Items);
        history.Add(new string('b', ClipHistory.MaxLength));
        Assert.Single(history.Items);
    }

    [Fact]
    public void Repeated_text_moves_to_the_top_instead_of_duplicating()
    {
        var history = new ClipHistory();
        history.Add("um");
        history.Add("dois");
        history.Add("um");
        Assert.Equal(["um", "dois"], history.Items);
    }

    [Fact]
    public void Keeps_the_newest_twenty_and_drops_the_oldest()
    {
        var history = new ClipHistory();
        for (var i = 0; i < ClipHistory.Capacity + 2; i++) history.Add($"item {i}");
        Assert.Equal(ClipHistory.Capacity, history.Items.Count);
        Assert.Equal("item 21", history.Items[0]);
        Assert.Equal("item 2", history.Items[^1]);
    }

    [Fact]
    public void Removes_one_entry_and_clears_all()
    {
        var history = new ClipHistory();
        history.Add("a");
        history.Add("b");
        history.Add("c");
        history.Remove(1);
        Assert.Equal(["c", "a"], history.Items);
        history.Clear();
        Assert.Empty(history.Items);
    }

    [Fact]
    public void Notifies_when_the_list_changes()
    {
        var history = new ClipHistory();
        var changes = 0;
        history.Changed += () => changes++;
        history.Add("a");
        history.Add("   ");
        history.Remove(0);
        history.Clear();
        Assert.Equal(2, changes);
    }

    [Theory]
    [InlineData("ExcludeClipboardContentFromMonitorProcessing")]
    [InlineData("Clipboard Viewer Ignore")]
    [InlineData("clipboard viewer ignore")]
    public void Private_formats_are_not_kept(string format)
    {
        Assert.True(ClipHistory.IsPrivate([DataFormatsText, format], null));
    }

    [Fact]
    public void Dword_zero_in_can_include_is_private_and_other_values_are_not()
    {
        Assert.True(ClipHistory.IsPrivate([DataFormatsText], 0));
        Assert.False(ClipHistory.IsPrivate([DataFormatsText], 1));
        Assert.False(ClipHistory.IsPrivate([DataFormatsText], null));
    }

    [Fact]
    public void An_unreadable_can_include_mark_counts_as_private()
    {
        Assert.Null(ClipHistory.HistoryFlag([DataFormatsText], null));
        Assert.Equal(0u, ClipHistory.HistoryFlag([DataFormatsText, "CanIncludeInClipboardHistory"], null));
        Assert.Equal(0u, ClipHistory.HistoryFlag([DataFormatsText, "CanIncludeInClipboardHistory"], [1, 0]));
        Assert.Equal(1u, ClipHistory.HistoryFlag([DataFormatsText, "CanIncludeInClipboardHistory"], [1, 0, 0, 0]));
    }
}
