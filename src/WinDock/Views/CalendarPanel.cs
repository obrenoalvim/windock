using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Views;

public sealed class CalendarPanel : Flyout
{
    const int Week = 7;
    const int Weeks = 6;

    readonly CalendarWidget widget;
    readonly TextBlock title;
    readonly UniformGrid cells = new() { Columns = Week, Rows = Weeks };
    readonly StackPanel monthList = new() { MinHeight = 48 };
    readonly TextBlock next;
    readonly Button previous;
    DateOnly shown;

    public CalendarPanel(CalendarWidget widget, bool dark, DateOnly start) : base(dark)
    {
        this.widget = widget;
        shown = new DateOnly(start.Year, start.Month, 1);
        var culture = Loc.Instance.Culture;

        title = Text("", 13, font: Display);
        title.TextAlignment = TextAlignment.Center;
        previous = Nav(Glyph("\uE76B", 11), Loc.T("calendarPrev"), () => Move(-1));
        var upcoming = Nav(Glyph("\uE76C", 11), Loc.T("calendarNextMonth"), () => Move(1));
        var today = Nav(Text(Loc.T("calendarToday"), 10.5), Loc.T("calendarToday"), () =>
        {
            shown = new DateOnly(Today.Year, Today.Month, 1);
            Fill();
        });
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        DockPanel.SetDock(previous, Dock.Left);
        DockPanel.SetDock(today, Dock.Right);
        DockPanel.SetDock(upcoming, Dock.Right);
        header.Children.Add(previous);
        header.Children.Add(today);
        header.Children.Add(upcoming);
        header.Children.Add(title);

        var heads = new UniformGrid { Columns = Week, Margin = new Thickness(0, 0, 0, 4) };
        for (var i = 0; i < Week; i++)
        {
            var day = (int)culture.DateTimeFormat.FirstDayOfWeek + i;
            var label = Text(culture.DateTimeFormat.ShortestDayNames[day % Week], 10, muted: true);
            label.TextAlignment = TextAlignment.Center;
            heads.Children.Add(label);
        }

        next = Text("", 11);
        next.TextWrapping = TextWrapping.Wrap;
        next.TextTrimming = TextTrimming.None;
        next.Margin = new Thickness(0, 8, 0, 0);
        var footer = new StackPanel { Children = { monthList, next }, Visibility = widget.Holidays ? Visibility.Visible : Visibility.Collapsed };

        SetBody(new StackPanel { Width = 280, Children = { header, heads, cells, footer } });
        Fill();
        widget.Changed += Fill;
        Closed += (_, _) => widget.Changed -= Fill;
        KeyDown += (_, e) =>
        {
            if (e.Key is not (Key.Left or Key.Right)) return;
            e.Handled = true;
            Move(e.Key == Key.Left ? -1 : 1);
        };
        MouseWheel += (_, e) => Move(e.Delta < 0 ? 1 : -1);
        Loaded += (_, _) => previous.Focus();
    }

    static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    Button Nav(UIElement content, string name, Action step)
    {
        var chip = new Border
        {
            Padding = new Thickness(8, 4, 8, 4),
            CornerRadius = new CornerRadius(8),
            BorderBrush = Track,
            BorderThickness = new Thickness(1),
            Child = content
        };
        var button = Bare(chip, name, step);
        button.GotKeyboardFocus += (_, _) => chip.BorderBrush = Ink;
        button.LostKeyboardFocus += (_, _) => chip.BorderBrush = Track;
        return button;
    }

    void Move(int months)
    {
        shown = shown.AddMonths(months);
        Fill();
    }

    void Fill()
    {
        var culture = Loc.Instance.Culture;
        title.Text = shown.ToString("Y", culture);
        cells.Children.Clear();
        foreach (var date in CalendarMath.Grid(shown.Year, shown.Month, culture.DateTimeFormat.FirstDayOfWeek))
            cells.Children.Add(Cell(date, culture));
        if (widget.Holidays) FillFooter(culture);
    }

    UIElement Cell(DateOnly date, CultureInfo culture)
    {
        var today = date == Today;
        var holiday = widget.HolidayOn(date);
        var face = Paint(Dark ? "#1B1D24" : "#F7F8F8FA");
        var number = Text(date.Day.ToString(CultureInfo.InvariantCulture), 11);
        number.TextAlignment = TextAlignment.Center;
        number.HorizontalAlignment = HorizontalAlignment.Center;
        number.Foreground = today ? face : date.Month == shown.Month ? Ink : Muted;
        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { number } };
        if (holiday is not null)
        {
            AutomationProperties.SetName(number, $"{date.ToString("D", culture)}: {Loc.T(holiday)}");
            stack.Children.Add(new Ellipse
            {
                Width = 4,
                Height = 4,
                Margin = new Thickness(0, 1, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Center,
                Fill = today ? face : Ink
            });
        }
        return new Border
        {
            Height = 30,
            CornerRadius = new CornerRadius(8),
            Background = today ? Ink : Brushes.Transparent,
            Child = stack
        };
    }

    void FillFooter(CultureInfo culture)
    {
        monthList.Children.Clear();
        var inMonth = widget.HolidaysIn(shown.Year).Where(h => h.Date.Month == shown.Month).ToList();
        if (inMonth.Count == 0) monthList.Children.Add(Text(Loc.T("calendarNoHolidays"), 11, muted: true));
        foreach (var (date, key) in inMonth)
            monthList.Children.Add(Text($"{date.ToString("M", culture)} · {Loc.T(key)}", 11));
        next.Text = widget.NextHoliday(Today) is { } found
            ? Loc.F("calendarNext", Loc.T(found.Key), DaysLeft(found.Date))
            : "";
    }

    static string DaysLeft(DateOnly date) => (date.DayNumber - Today.DayNumber) switch
    {
        0 => Loc.T("calendarDaysToday"),
        1 => Loc.T("calendarDaysTomorrow"),
        var days => Loc.F("calendarDaysLeft", days)
    };
}
