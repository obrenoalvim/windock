using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;
using WinDock.Views;

namespace WinDock.Tests;

[Collection("Language")]
public class CalendarTests
{
    static readonly DateOnly Christmas = new(2026, 12, 25);

    static CalendarWidget Widget(bool holidays = true)
    {
        var spec = new WidgetSpec { Kind = WidgetSpec.Calendar };
        spec.Set("holidays", holidays ? 1 : 0);
        return new CalendarWidget("cal", spec);
    }

    [Theory]
    [InlineData(2024, 3, 31)]
    [InlineData(2025, 4, 20)]
    [InlineData(2026, 4, 5)]
    [InlineData(2027, 3, 28)]
    public void Easter_follows_the_gregorian_computus(int year, int month, int day) =>
        Assert.Equal(new DateOnly(year, month, day), CalendarMath.Easter(year));

    [Fact]
    public void Good_friday_is_two_days_before_easter()
    {
        var holidays = CalendarMath.Holidays(2026);
        Assert.Contains((new DateOnly(2026, 4, 3), "holidayGoodFriday"), holidays);
    }

    [Fact]
    public void Black_consciousness_day_is_a_holiday_only_from_2024()
    {
        Assert.DoesNotContain(new DateOnly(2023, 11, 20), CalendarMath.Holidays(2023).Select(h => h.Date));
        Assert.Contains(new DateOnly(2024, 11, 20), CalendarMath.Holidays(2024).Select(h => h.Date));
    }

    [Theory]
    [InlineData(DayOfWeek.Sunday)]
    [InlineData(DayOfWeek.Monday)]
    public void Month_grid_has_six_weeks_starting_on_the_chosen_day(DayOfWeek first)
    {
        var cells = CalendarMath.Grid(2026, 12, first);
        Assert.Equal(42, cells.Length);
        Assert.Equal(first, cells[0].DayOfWeek);
        Assert.Equal(new DateOnly(2026, 12, 1), cells.First(d => d.Month == 12));
        Assert.Equal(new DateOnly(2026, 12, 31), cells.Last(d => d.Month == 12));
    }

    [Theory]
    [InlineData(2027, 28)]
    [InlineData(2028, 29)]
    public void February_shows_28_or_29_days(int year, int days) =>
        Assert.Equal(days, CalendarMath.Grid(year, 2, DayOfWeek.Sunday).Count(d => d.Month == 2));

    [Fact]
    public void Due_wakes_only_at_the_turn_of_the_day()
    {
        var widget = Widget();
        Assert.Equal(new DateTime(2026, 12, 24), widget.Due(new DateTime(2026, 12, 23, 15, 30, 0)));
        Assert.Equal(new DateTime(2026, 12, 24), widget.Due(new DateTime(2026, 12, 23, 0, 0, 0)));
    }

    [Fact]
    public void Tile_shows_the_day_and_the_holiday_name_on_christmas()
    {
        var widget = Widget();
        widget.Tick(Christmas.ToDateTime(new TimeOnly(10, 0)));
        var culture = Loc.Instance.Culture;
        Assert.Equal("25", widget.Face!.Value);
        Assert.Equal(Christmas.ToString("MMM", culture).Replace(".", ""), widget.Face.Caption);
        Assert.Equal($"{Christmas.ToString("D", culture)} · {Loc.T("holidayChristmas")}", widget.Face.Tip);
    }

    [Fact]
    public void Holiday_is_left_out_when_the_option_is_off()
    {
        var widget = Widget(holidays: false);
        widget.Tick(Christmas.ToDateTime(new TimeOnly(10, 0)));
        Assert.DoesNotContain(Loc.T("holidayChristmas"), widget.Face!.Tip);
        Assert.Null(widget.NextHoliday(Christmas));
    }

    [Fact]
    public void Next_holiday_after_christmas_is_new_years_day_of_the_next_year()
    {
        var next = Widget().NextHoliday(new DateOnly(2026, 12, 26));
        Assert.NotNull(next);
        Assert.Equal(new DateOnly(2027, 1, 1), next.Value.Date);
        Assert.Equal("holidayNewYear", next.Value.Key);
    }

    [Fact]
    public void Holidays_option_is_on_by_default_only_in_brazil()
    {
        var brazil = RegionInfo.CurrentRegion.TwoLetterISORegionName == "BR" ? 1 : 0;
        Assert.Equal(brazil, WidgetOptions.Read(new WidgetSpec { Kind = WidgetSpec.Calendar }, "holidays"));
    }

    [Fact]
    public void Tile_text_follows_the_language()
    {
        var widget = Widget();
        Loc.Instance.Set(Loc.Portuguese);
        try
        {
            widget.Tick(Christmas.ToDateTime(new TimeOnly(10, 0)));
            Assert.Contains("dezembro", widget.Face!.Tip);
        }
        finally
        {
            Loc.Instance.Set(Loc.English);
        }
    }

    [Fact]
    public void Panel_names_the_holiday_day_for_the_narrator_and_hides_it_when_the_option_is_off()
    {
        var on = PanelNames(Widget());
        var off = PanelNames(Widget(holidays: false));
        Assert.Contains($"{Christmas.ToString("D", Loc.Instance.Culture)}: {Loc.T("holidayChristmas")}", on);
        Assert.DoesNotContain(off, name => name.Contains(Loc.T("holidayChristmas")));
    }

    [Fact]
    public void An_open_panel_is_redrawn_when_the_day_turns()
    {
        var widget = Widget();
        var evening = new DateTime(2026, 12, 24, 23, 0, 0);
        widget.Tick(evening);
        OnPanel(widget, body =>
        {
            var cells = Descendants(body).OfType<System.Windows.Controls.Primitives.UniformGrid>().Single(g => g.Rows == 6);
            var first = cells.Children[0];
            widget.Tick(evening.AddMinutes(30));
            Assert.Same(first, cells.Children[0]);
            widget.Tick(evening.AddHours(1));
            Assert.NotSame(first, cells.Children[0]);
        });
    }

    static List<string> PanelNames(CalendarWidget widget)
    {
        List<string> names = [];
        OnPanel(widget, body => names = [.. Descendants(body).OfType<TextBlock>().Select(AutomationProperties.GetName).Where(n => n.Length > 0)]);
        return names;
    }

    static void OnPanel(CalendarWidget widget, Action<FrameworkElement> check)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                if (app.Resources.MergedDictionaries.Count == 0)
                    app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/WinDock;component/Themes/Theme.xaml") });
                var panel = new CalendarPanel(widget, true, new DateOnly(2026, 12, 1));
                var body = (FrameworkElement)panel.Content;
                body.Measure(new Size(400, 600));
                body.Arrange(new Rect(0, 0, 400, 600));
                body.UpdateLayout();
                check(body);
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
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
