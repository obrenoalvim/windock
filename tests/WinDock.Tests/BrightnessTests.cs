using System.Collections.Concurrent;
using System.Windows;
using WinDock.Services;

namespace WinDock.Tests;

[Collection("Language")]
public class BrightnessTests
{
    static readonly TimeSpan Soon = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task A_slow_monitor_gets_one_write_at_a_time_ending_on_the_last_value()
    {
        using var started = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var writes = new ConcurrentQueue<double>();
        var writer = new LatestWrite(level =>
        {
            if (level == 0.4)
            {
                started.Set();
                release.Wait(Soon);
            }
            writes.Enqueue(level);
        });
        writer.Want(0.4);
        var first = writer.Flush();
        Assert.True(started.Wait(Soon));
        writer.Want(0.6);
        var second = writer.Flush();
        writer.Want(0.8);
        var third = writer.Flush();
        await Task.WhenAny(third, Task.Delay(200));
        release.Set();
        await Task.WhenAll(first, second, third).WaitAsync(Soon);
        Assert.Equal([0.4, 0.8], writes);
    }

    [Fact]
    public void Closing_the_panel_right_after_a_step_still_applies_it()
    {
        var writes = new ConcurrentQueue<double>();
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                if (app.Resources.MergedDictionaries.Count == 0)
                    app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/WinDock;component/Themes/Theme.xaml") });
                var writer = new LatestWrite(writes.Enqueue);
                var panel = new WinDock.Views.QuickPanel(true, 0, writer);
                panel.ShowLevel(0.5);
                panel.Level.Value = 80;
                panel.Close();
                Assert.True(writer.Done.Wait(Soon));
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
        Assert.Equal([0.8], writes);
    }
}
