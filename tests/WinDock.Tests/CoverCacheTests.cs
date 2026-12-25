using System.Windows.Media;
using WinDock.Services;

namespace WinDock.Tests;

public class CoverCacheTests
{
    static Task<ImageSource?> Ready(ImageSource? image) => Task.FromResult(image);

    [Fact]
    public async Task A_cover_published_after_the_new_title_replaces_the_previous_one()
    {
        var covers = new CoverCache();
        ImageSource previous = new DrawingImage(), right = new DrawingImage();

        await covers.Get("player|new song", () => Ready(previous));
        Assert.Same(previous, await covers.Get("player|new song", () => Ready(right)));
        covers.Clear();

        Assert.Same(right, await covers.Get("player|new song", () => Ready(right)));
    }

    [Fact]
    public async Task A_slow_read_started_before_the_change_does_not_overwrite_the_newer_cover()
    {
        var covers = new CoverCache();
        ImageSource previous = new DrawingImage(), right = new DrawingImage();
        var slow = new TaskCompletionSource<ImageSource?>();

        var first = covers.Get("player|new song", () => slow.Task);
        covers.Clear();
        await covers.Get("player|new song", () => Ready(right));
        slow.SetResult(previous);
        await first;

        Assert.Same(right, await covers.Get("player|new song", () => Ready(previous)));
    }

    [Fact]
    public async Task A_missing_cover_is_read_again()
    {
        var covers = new CoverCache();
        var right = new DrawingImage();

        await covers.Get("player|song", () => Ready(null));

        Assert.Same(right, await covers.Get("player|song", () => Ready(right)));
    }
}
