using System.Diagnostics;
using System.Globalization;
using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

[Collection("Language")]
public class DiskTests
{
    [Theory]
    [InlineData(128849018880, "120 GB")]
    [InlineData(998579896320, "930 GB")]
    [InlineData(1098437885952, "1023 GB")]
    [InlineData(10200547328, "9.5 GB")]
    [InlineData(10695475139, "10 GB")]
    [InlineData((long)(1023.4 * 1073741824), "1023 GB")]
    [InlineData((long)(1023.6 * 1073741824), "1.0 TB")]
    [InlineData(1099511627776, "1.0 TB")]
    [InlineData(2199023255552, "2.0 TB")]
    public void Size_text_uses_gb_or_tb_with_one_decimal_below_ten(long bytes, string text) =>
        Assert.Equal(text, Disks.Size(bytes, CultureInfo.InvariantCulture));

    [Fact]
    public void Shown_drive_starts_on_windows_and_keeps_the_choice_when_it_vanishes()
    {
        var system = new Disk(Disks.SystemRoot, "", 100, 1000);
        var other = new Disk(@"R:\", "", 500, 1000);
        var disk = new DiskWidget("disk", new WidgetSpec { Kind = WidgetSpec.Disk });

        disk.Show([system, other]);
        Assert.Equal(Disks.SystemRoot, disk.Shown!.Root);

        disk.Choose(@"R:\");
        Assert.Equal(@"R:\", disk.Shown!.Root);

        disk.Show([system]);
        Assert.Equal(Disks.SystemRoot, disk.Shown!.Root);
        Assert.Equal(@"R:\", disk.Spec.Text);
    }

    [Fact]
    public void Low_space_warns_once_and_only_again_after_going_above_twelve_percent()
    {
        var disk = new DiskWidget("disk", new WidgetSpec { Kind = WidgetSpec.Disk, Text = @"W:\" });
        var other = new DiskWidget("other", new WidgetSpec { Kind = WidgetSpec.Disk, Text = @"W:\" });
        var alerts = new List<string>();
        disk.Alert += alerts.Add;
        other.Alert += alerts.Add;
        static Disk At(long free) => new(@"W:\", "", free, 1000);

        disk.Show([At(100)]);
        Assert.Empty(alerts);

        disk.Show([At(99)]);
        disk.Show([At(99)]);
        other.Show([At(99)]);
        Assert.Single(alerts);

        disk.Show([At(110)]);
        Assert.Single(alerts);

        disk.Show([At(120)]);
        disk.Show([At(99)]);
        Assert.Equal(2, alerts.Count);
    }

    [Fact]
    public async Task Only_the_bad_drive_is_left_out_and_a_stuck_one_is_not_probed_twice()
    {
        using var release = new ManualResetEventSlim();
        var probes = 0;
        var first = new Disk(@"G:\", "", 1, 2);
        var last = new Disk(@"J:\", "", 1, 2);
        (string, Func<Disk?>)[] drives =
        [
            (first.Root, () => first),
            (@"H:\", () => throw new IOException("drive")),
            (@"I:\", () =>
            {
                Interlocked.Increment(ref probes);
                release.Wait();
                return null;
            }),
            (last.Root, () => last)
        ];

        var watch = Stopwatch.StartNew();
        Assert.Equal([first, last], await Disks.ReadAsync(() => drives));
        Assert.Equal([first, last], await Disks.ReadAsync(() => drives));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(8));
        Assert.Equal(1, probes);
        release.Set();
    }
}
