using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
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
        return new CalendarWidget("cal", spec, _ => throw new InvalidOperationException());
    }

    const string Secret = "https://exemplo.test/SEGREDO/agenda.ics";

    static CalendarWidget Linked(params AgendaEvent[] events)
    {
        var spec = new WidgetSpec { Kind = WidgetSpec.Calendar, Text = Secret };
        spec.Set("holidays", 1);
        var monitor = new AgendaMonitor(Secret, _ => Task.FromResult(new AgendaRead(events, 0, FeedFailure.None)));
        monitor.Tick(new DateTime(2027, 1, 5, 9, 0, 0));
        return new CalendarWidget("cal", spec, _ => monitor);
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
        OnPanel(widget, body => names = [.. Descendants(body).OfType<Button>().Select(AutomationProperties.GetName).Where(n => n.Length > 0)]);
        return names;
    }

    [Fact]
    public void Panel_marks_event_and_holiday_days_lists_the_chosen_day_and_never_shows_the_address()
    {
        var widget = Linked(
            new AgendaEvent("Dentista", new DateTime(2027, 1, 5, 14, 0, 0), new DateTime(2027, 1, 5, 15, 0, 0), false),
            new AgendaEvent("", new DateTime(2027, 1, 5), new DateTime(2027, 1, 7), true),
            new AgendaEvent("Virada", new DateTime(2027, 1, 1), new DateTime(2027, 1, 2), true));
        var strings = new List<string>();
        Loc.Instance.Set(Loc.Portuguese);
        try
        {
            OnPanel(widget, body =>
            {
                var jan1 = Cell(body, new DateOnly(2027, 1, 1));
                Assert.Single(Ellipses(jan1, filled: true));
                Assert.Single(Ellipses(jan1, filled: false));

                var jan5 = Cell(body, new DateOnly(2027, 1, 5));
                Assert.Empty(Ellipses(jan5, filled: true));
                Assert.Single(Ellipses(jan5, filled: false));
                Assert.Contains(Loc.F("agendaCount", 2), AutomationProperties.GetName(jan5));

                var texts = Texts(body);
                Assert.Contains("14:00", texts);
                Assert.Contains("Dentista", texts);
                Assert.Contains(Loc.T("agendaAllDay"), texts);
                Assert.Contains(Loc.T("agendaNoTitle"), texts);

                Click(Cell(body, new DateOnly(2027, 1, 7)));
                texts = Texts(body);
                Assert.Contains(Loc.T("agendaNoEvents"), texts);
                Assert.DoesNotContain("Dentista", texts);
                Assert.True(IsOutlined(Cell(body, new DateOnly(2027, 1, 7))));
                Assert.False(IsOutlined(Cell(body, new DateOnly(2027, 1, 5))));

                Click(Cell(body, new DateOnly(2027, 1, 5)));
                Assert.Contains("Dentista", Texts(body));

                strings.AddRange(Texts(body));
                strings.AddRange(Descendants(body).Select(AutomationProperties.GetName));
                strings.AddRange(Descendants(body).OfType<TextBox>().Select(t => t.Text));
            }, new DateOnly(2027, 1, 5));
        }
        finally { Loc.Instance.Set(Loc.English); }

        Assert.All(strings, s => Assert.DoesNotContain("SEGREDO", s));
    }

    [Fact]
    public void Open_panel_is_redrawn_right_after_linking_changing_and_disconnecting()
    {
        const string first = "https://exemplo.test/a.ics", second = "https://exemplo.test/b.ics";
        var pending = new TaskCompletionSource<AgendaRead>();
        var reads = 0;
        var day = new DateTime(2027, 1, 5);
        var loaded = new AgendaMonitor(first, _ => reads++ == 0
            ? Task.FromResult(new AgendaRead([new AgendaEvent("Dentista", day.AddHours(14), day.AddHours(15), false)], 0, FeedFailure.None))
            : pending.Task);
        loaded.Tick(day);
        var waiting = new AgendaMonitor(second, _ => pending.Task);
        var spec = new WidgetSpec { Kind = WidgetSpec.Calendar };
        spec.Set("holidays", 0);
        var widget = new CalendarWidget("cal", spec, address => address == first ? loaded : waiting);
        widget.Tick(day);

        OnPanel(widget, body =>
        {
            AssertUnlinked(body);

            Link(body, "agendaLink", first);
            AssertLinked(body);
            Assert.Contains("Dentista", Texts(body));
            Assert.Single(Ellipses(Cell(body, new DateOnly(2027, 1, 5)), filled: false));

            Link(body, "agendaChange", second);
            AssertLinked(body);
            Assert.Equal(Visibility.Visible, Block(body, Loc.T("agendaReading")).Visibility);
            Assert.DoesNotContain("Dentista", Texts(body));
            Assert.Empty(Ellipses(Cell(body, new DateOnly(2027, 1, 5)), filled: false));

            Link(body, "agendaChange", first);
            Assert.Contains("Dentista", Texts(body));
            Assert.DoesNotContain(Loc.T("agendaReading"), Texts(body));

            Click(Named(body, Loc.T("agendaOff")));
            body.UpdateLayout();
            AssertUnlinked(body);
        }, new DateOnly(2027, 1, 5));
    }

    static Button Named(FrameworkElement body, string name) =>
        Descendants(body).OfType<Button>().Single(b => AutomationProperties.GetName(b) == name);

    static TextBlock Block(FrameworkElement body, string text) =>
        Descendants(body).OfType<TextBlock>().Single(t => t.Text == text);

    static void Link(FrameworkElement body, string button, string address)
    {
        Click(Named(body, Loc.T(button)));
        body.UpdateLayout();
        Descendants(body).OfType<TextBox>().Single().Text = address;
        Click(Named(body, Loc.T("apply")));
        body.UpdateLayout();
    }

    static void AssertLinked(FrameworkElement body)
    {
        Assert.Equal(Visibility.Collapsed, Named(body, Loc.T("agendaLink")).Visibility);
        foreach (var key in new[] { "agendaRefresh", "agendaChange", "agendaOff" })
            Assert.Equal(Visibility.Visible, Named(body, Loc.T(key)).Visibility);
    }

    static void AssertUnlinked(FrameworkElement body)
    {
        Assert.Equal(Visibility.Visible, Named(body, Loc.T("agendaLink")).Visibility);
        foreach (var key in new[] { "agendaRefresh", "agendaChange", "agendaOff" })
            Assert.Equal(Visibility.Collapsed, Named(body, Loc.T(key)).Visibility);
        Assert.Empty(Ellipses(Cell(body, new DateOnly(2027, 1, 5)), filled: false));
        Assert.DoesNotContain("Dentista", Texts(body));
        Assert.DoesNotContain(Loc.T("agendaReading"), Texts(body));
    }

    static Button Cell(FrameworkElement body, DateOnly date) =>
        Descendants(body).OfType<Button>().Single(b => b.Tag is DateOnly d && d == date);

    static void Click(Button cell) => cell.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    static bool IsOutlined(Button cell) => ((Border)cell.Content).BorderBrush is SolidColorBrush { Color.A: > 0 };

    static List<Ellipse> Ellipses(Button cell, bool filled) =>
        Descendants(cell).OfType<Ellipse>().Where(e => filled ? e.Fill is not null : e.Stroke is not null).ToList();

    static List<string> Texts(FrameworkElement body) =>
        Descendants(body).OfType<TextBlock>().Select(t => t.Text).ToList();

    static void OnPanel(CalendarWidget widget, Action<FrameworkElement> check, DateOnly? start = null)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                if (app.Resources.MergedDictionaries.Count == 0)
                    app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/WinDock;component/Themes/Theme.xaml") });
                var panel = new CalendarPanel(widget, true, start ?? new DateOnly(2026, 12, 1));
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
