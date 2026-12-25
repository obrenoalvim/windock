using System.Windows;
using System.Windows.Controls;
using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

[Collection("Language")]
public sealed class AppUsageTests
{
    static readonly DateTime Base = new(2026, 12, 1, 10, 0, 0);
    static readonly DateOnly Day = DateOnly.FromDateTime(Base);

    static double Seconds(AppUsage usage, string app) => usage.Top(Day, 99).FirstOrDefault(p => p.App == app).Seconds;

    [Fact]
    public void A_full_screen_game_or_movie_without_input_still_counts_for_two_hours()
    {
        var start = new DateTime(2026, 12, 1, 10, 0, 0);
        var usage = new AppUsage();
        usage.Sample(start, TimeSpan.FromMinutes(30), "jogo.exe", fullScreen: true);
        usage.Sample(start.AddSeconds(5), TimeSpan.FromMinutes(30), "jogo.exe", fullScreen: true);
        Assert.Equal(5, usage.Total(new DateOnly(2026, 12, 1)));
        usage.Sample(start.AddSeconds(10), TimeSpan.FromHours(3), "jogo.exe", fullScreen: true);
        usage.Sample(start.AddSeconds(15), TimeSpan.FromHours(3), "jogo.exe", fullScreen: true);
        Assert.True(usage.Total(new DateOnly(2026, 12, 1)) <= 10);
    }

    [Fact]
    public void Time_goes_to_the_program_that_was_in_front()
    {
        var usage = new AppUsage();
        usage.Add(Base, "a.exe");
        usage.Add(Base.AddSeconds(5), "b.exe");
        usage.Add(Base.AddSeconds(12), null);
        Assert.Equal(5, Seconds(usage, "a.exe"));
        Assert.Equal(7, Seconds(usage, "b.exe"));
        Assert.Equal(12, usage.Total(Day));
    }

    [Fact]
    public void A_gap_over_thirty_seconds_does_not_count_but_thirty_does()
    {
        var usage = new AppUsage();
        usage.Add(Base, "a.exe");
        usage.Add(Base.AddSeconds(31), "a.exe");
        Assert.Equal(0, usage.Total(Day));
        usage.Add(Base.AddSeconds(61), "a.exe");
        Assert.Equal(30, usage.Total(Day));
    }

    [Fact]
    public void Time_away_counts_only_up_to_five_minutes_without_input()
    {
        var usage = new AppUsage();
        for (var s = 0; s <= 600; s += 5) usage.Sample(Base.AddSeconds(s), TimeSpan.FromSeconds(s), "a.exe");
        Assert.Equal(300, usage.Total(Day));
        for (var s = 605; s <= 620; s += 5) usage.Sample(Base.AddSeconds(s), TimeSpan.FromSeconds(s - 605), "a.exe");
        Assert.Equal(315, usage.Total(Day));
    }

    [Fact]
    public void A_limit_reached_between_two_samples_counts_up_to_the_limit()
    {
        var usage = new AppUsage();
        usage.Sample(Base.AddSeconds(300), TimeSpan.FromSeconds(298), "a.exe");
        usage.Sample(Base.AddSeconds(305), TimeSpan.FromSeconds(303), "a.exe");
        Assert.Equal(2, usage.Total(Day));
    }

    [Fact]
    public void Time_while_the_meter_was_stopped_does_not_count()
    {
        var meter = new UsageMeter();
        meter.Hold();
        meter.Data.Clear();
        meter.Data.Add(Base, "a.exe");
        meter.Data.Add(Base.AddSeconds(5), "a.exe");
        meter.Release();
        meter.Hold();
        meter.Data.Add(Base.AddSeconds(20), "a.exe");
        meter.Release();
        Assert.Equal(5, meter.Data.Total(Day));
    }

    [Fact]
    public void Missing_data_is_zero_and_empty()
    {
        var usage = new AppUsage();
        Assert.Equal(0, usage.Total(Day));
        Assert.Empty(usage.Top(Day, 8));
    }

    [Fact]
    public void Time_is_split_at_midnight_between_the_two_days()
    {
        var usage = new AppUsage();
        usage.Add(new DateTime(2026, 12, 1, 23, 59, 50), "a.exe");
        usage.Add(new DateTime(2026, 12, 2, 0, 0, 10), null);
        Assert.Equal(10, usage.Total(new DateOnly(2026, 12, 1)));
        Assert.Equal(10, usage.Total(new DateOnly(2026, 12, 2)));
    }

    [Fact]
    public void Only_the_last_seven_days_are_kept()
    {
        var usage = new AppUsage();
        usage.Add(Base, "a.exe");
        usage.Add(Base.AddSeconds(10), "a.exe");
        usage.Add(Base.AddDays(6), "a.exe");
        Assert.Equal(10, usage.Total(Day));
        usage.Add(Base.AddDays(7), "a.exe");
        Assert.Equal(0, usage.Total(Day));
    }

    [Fact]
    public void A_clock_set_back_does_not_freeze_the_count()
    {
        var usage = new AppUsage();
        usage.Add(Base.AddSeconds(10), "a.exe");
        usage.Add(Base.AddSeconds(5), "a.exe");
        usage.Add(Base.AddSeconds(12), "a.exe");
        Assert.Equal(7, usage.Total(Day));
    }

    [Fact]
    public void A_saved_day_ahead_of_a_clock_set_back_is_not_lost()
    {
        var back = AppUsage.Parse("{\"2026-12-03\":{\"a.exe\":30}}", Day);
        Assert.Equal(30, back.Total(new DateOnly(2026, 12, 3)));
    }

    [Fact]
    public void Durations_read_in_hours_and_minutes_and_round_once()
    {
        Assert.Equal("3 h 20 min", AppUsage.Long(3 * 3600 + 20 * 60));
        Assert.Equal("3h 20", AppUsage.Short(3 * 3600 + 20 * 60));
        Assert.Equal("45 min", AppUsage.Long(45 * 60));
        Assert.Equal("59 min", AppUsage.Short(59.4 * 60));
        Assert.Equal("1 h 00 min", AppUsage.Long(59.5 * 60));
        Assert.Equal("0 min", AppUsage.Short(0));
    }

    [Fact]
    public void A_broken_file_reads_as_empty()
    {
        var usage = AppUsage.Parse("{ quebrado", Day);
        Assert.Equal(0, usage.Total(Day));
        Assert.Empty(usage.Top(Day, 8));
    }

    [Fact]
    public void A_saved_file_comes_back_with_the_same_totals()
    {
        var usage = new AppUsage();
        usage.Add(Base, "a.exe");
        usage.Add(Base.AddSeconds(5), "b.exe");
        usage.Add(Base.AddSeconds(12), null);
        var back = AppUsage.Parse(usage.Serialize(), Day);
        Assert.Equal(12, back.Total(Day));
        Assert.Equal(7, Seconds(back, "b.exe"));
    }

    [Fact]
    public void The_saved_text_has_only_program_names_dates_and_seconds()
    {
        var usage = new AppUsage();
        usage.Add(Base, "editor.exe");
        usage.Add(Base.AddSeconds(5), "editor.exe");
        usage.Add(Base.AddSeconds(9), null);
        var text = usage.Serialize();
        Assert.Contains("editor.exe", text);
        Assert.Contains("2026-12-01", text);
        Assert.DoesNotContain("\\", text);
        Assert.DoesNotContain("/", text);
    }

    [Fact]
    public void The_tile_says_nothing_is_measured_before_any_time()
    {
        var widget = new UsageWidget("usage", new WidgetSpec { Kind = WidgetSpec.Usage }, new UsageMeter());
        widget.Tick(Base);
        Assert.Equal(Loc.T("usageEmpty"), widget.Tip);
    }

    [Fact]
    public void Usage_panel_opens_empty_with_its_message_and_privacy_line()
    {
        Exception? failure = null;
        var empty = false;
        var privacy = false;
        var thread = new Thread(() =>
        {
            try
            {
                var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                if (app.Resources.MergedDictionaries.Count == 0)
                    app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/WinDock;component/Themes/Theme.xaml") });
                var panel = new WinDock.Views.UsagePanel(new UsageMeter(), true);
                var body = (FrameworkElement)panel.Content;
                body.Measure(new Size(400, 600));
                body.Arrange(new Rect(0, 0, 400, 600));
                body.UpdateLayout();
                var texts = Descendants(body).OfType<TextBlock>().ToList();
                empty = texts.Any(t => t.Text == Loc.T("usageEmpty") && t.Visibility == Visibility.Visible);
                privacy = texts.Any(t => t.Text == Loc.T("usageNote"));
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
        Assert.True(empty);
        Assert.True(privacy);
    }

    static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (var i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var deeper in Descendants(child)) yield return deeper;
        }
    }
}
