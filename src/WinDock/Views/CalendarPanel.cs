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
    const double DayListHeight = 112;

    readonly CalendarWidget widget;
    readonly TextBlock title;
    readonly UniformGrid cells = new() { Columns = Week, Rows = Weeks };
    readonly TextBlock dayTitle;
    readonly StackPanel dayList = new();
    readonly ScrollViewer dayScroll;
    readonly StackPanel monthList = new() { MinHeight = 48 };
    readonly TextBlock next;
    readonly TextBlock agendaStatus;
    readonly Button link;
    readonly Button refresh;
    readonly Button change;
    readonly Button off;
    readonly StackPanel editor = new() { Visibility = Visibility.Collapsed };
    readonly TextBox address;
    readonly TextBlock invalid;
    readonly Button previous;
    DateOnly shown;
    DateOnly selected;

    public CalendarPanel(CalendarWidget widget, bool dark, DateOnly start) : base(dark)
    {
        this.widget = widget;
        shown = new DateOnly(start.Year, start.Month, 1);
        selected = start;
        var culture = Loc.Instance.Culture;

        title = Text("", 13, font: Display);
        title.TextAlignment = TextAlignment.Center;
        previous = Nav(Glyph("\uE76B", 11), Loc.T("calendarPrev"), () => Move(-1));
        var upcoming = Nav(Glyph("\uE76C", 11), Loc.T("calendarNextMonth"), () => Move(1));
        var today = Nav(Text(Loc.T("calendarToday"), 10.5), Loc.T("calendarToday"), () => Jump(Today));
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

        dayTitle = Text("", 11);
        dayTitle.Margin = new Thickness(0, 8, 0, 4);
        dayScroll = new Scroller
        {
            Height = DayListHeight,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = dayList
        };

        next = Wrapped("", 11);
        next.Margin = new Thickness(0, 8, 0, 0);
        var footer = new StackPanel { Margin = new Thickness(0, 6, 0, 0), Children = { monthList, next }, Visibility = widget.Holidays ? Visibility.Visible : Visibility.Collapsed };

        agendaStatus = Wrapped("", 10.5, muted: true);
        agendaStatus.Margin = new Thickness(0, 8, 0, 0);
        link = Tool(Loc.T("agendaLink"), Edit);
        refresh = Tool(Loc.T("agendaRefresh"), widget.CheckNow);
        change = Tool(Loc.T("agendaChange"), Edit);
        off = Tool(Loc.T("agendaOff"), Disconnect);
        var tools = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
        tools.Children.Add(link);
        tools.Children.Add(refresh);
        tools.Children.Add(change);
        tools.Children.Add(off);

        address = Field(new TextBox { MaxLength = Uptime.MaxAddress, Margin = new Thickness(0, 0, 0, 6) });
        AutomationProperties.SetName(address, Loc.T("agendaAddressLabel"));
        address.KeyDown += (_, e) => { if (e.Key == Key.Enter) Save(); };
        invalid = Wrapped(Loc.T("agendaInvalid"), 10);
        invalid.Visibility = Visibility.Collapsed;
        editor.Children.Add(Wrapped(Loc.T("agendaAddressLabel"), 10, muted: true));
        editor.Children.Add(address);
        editor.Children.Add(Wrapped(Loc.T("agendaWhere"), 10, muted: true));
        editor.Children.Add(Wrapped(Loc.T("agendaPrivacy"), 10, muted: true));
        editor.Children.Add(invalid);
        var apply = Tool(Loc.T("apply"), Save);
        apply.HorizontalAlignment = HorizontalAlignment.Left;
        apply.Margin = new Thickness(0, 6, 0, 0);
        editor.Children.Add(apply);

        SetBody(new StackPanel
        {
            Width = 280,
            Children = { header, heads, cells, dayTitle, dayScroll, footer, agendaStatus, tools, editor }
        });
        Fill();
        widget.Changed += Fill;
        Closed += (_, _) => widget.Changed -= Fill;
        KeyDown += (_, e) =>
        {
            if (e.Key is not (Key.Left or Key.Right) || e.OriginalSource is TextBox) return;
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

    Button Tool(string text, Action click)
    {
        var button = Nav(Text(text, 11), text, click);
        button.Margin = new Thickness(0, 0, 6, 6);
        return button;
    }

    TextBlock Wrapped(string text, double size, bool muted = false)
    {
        var block = Text(text, size, muted);
        block.TextWrapping = TextWrapping.Wrap;
        block.TextTrimming = TextTrimming.None;
        return block;
    }

    void Move(int months)
    {
        var month = shown.AddMonths(months);
        Jump(month.Year == Today.Year && month.Month == Today.Month ? Today : month);
    }

    void Jump(DateOnly day)
    {
        shown = new DateOnly(day.Year, day.Month, 1);
        selected = day;
        Fill();
    }

    void Pick(DateOnly day)
    {
        selected = day;
        Fill();
    }

    void Fill()
    {
        var culture = Loc.Instance.Culture;
        var keyboard = cells.Children.OfType<Button>().Any(b => b.IsKeyboardFocusWithin);
        title.Text = shown.ToString("Y", culture);
        cells.Children.Clear();
        foreach (var date in CalendarMath.Grid(shown.Year, shown.Month, culture.DateTimeFormat.FirstDayOfWeek))
            cells.Children.Add(Cell(date, culture));
        if (keyboard) cells.Children.OfType<Button>().FirstOrDefault(b => (DateOnly)b.Tag! == selected)?.Focus();
        FillDay(culture);
        if (widget.Holidays) FillFooter(culture);
        FillAgenda();
    }

    UIElement Cell(DateOnly date, CultureInfo culture)
    {
        var today = date == Today;
        var chosen = date == selected;
        var holiday = widget.HolidayOn(date);
        var events = widget.EventsOn(date).Count;
        var face = Paint(Dark ? "#1B1D24" : "#F7F8F8FA");
        var number = Text(date.Day.ToString(CultureInfo.InvariantCulture), 11);
        number.TextAlignment = TextAlignment.Center;
        number.HorizontalAlignment = HorizontalAlignment.Center;
        number.Foreground = today ? face : date.Month == shown.Month ? Ink : Muted;
        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { number } };
        var marks = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 1, 0, 0) };
        var mark = today ? face : Ink;
        if (holiday is not null) marks.Children.Add(Mark(mark, filled: true));
        if (events > 0) marks.Children.Add(Mark(mark, filled: false));
        if (marks.Children.Count > 0) stack.Children.Add(marks);
        var body = new Border
        {
            Height = 30,
            CornerRadius = new CornerRadius(8),
            Background = today ? Ink : Brushes.Transparent,
            BorderBrush = chosen ? Ink : Brushes.Transparent,
            BorderThickness = new Thickness(1),
            Child = stack
        };
        var cell = Bare(body, CellName(date, culture, holiday, events), () => Pick(date));
        cell.Tag = date;
        cell.GotKeyboardFocus += (_, _) => body.BorderBrush = Ink;
        cell.LostKeyboardFocus += (_, _) => body.BorderBrush = chosen ? Ink : Brushes.Transparent;
        return cell;
    }

    static Ellipse Mark(Brush brush, bool filled) => filled
        ? new Ellipse { Width = 4, Height = 4, Margin = new Thickness(1, 0, 1, 0), Fill = brush }
        : new Ellipse { Width = 5, Height = 5, Margin = new Thickness(1, 0, 1, 0), Stroke = brush, StrokeThickness = 1 };

    static string CellName(DateOnly date, CultureInfo culture, string? holiday, int events)
    {
        var label = holiday is null ? date.ToString("D", culture) : $"{date.ToString("D", culture)}: {Loc.T(holiday)}";
        return events switch
        {
            0 => label,
            1 => $"{label}, {Loc.T("agendaCountOne")}",
            _ => $"{label}, {Loc.F("agendaCount", events)}"
        };
    }

    void FillDay(CultureInfo culture)
    {
        var linked = widget.Linked;
        dayTitle.Visibility = dayScroll.Visibility = linked ? Visibility.Visible : Visibility.Collapsed;
        dayTitle.Text = selected.ToString(Loc.Instance.Language == Loc.Portuguese ? "ddd, d MMM" : "ddd, MMM d", culture).Replace(".", "");
        dayList.Children.Clear();
        if (!widget.Ready) return;
        var events = widget.EventsOn(selected);
        var (from, to) = Agenda.Window(DateTime.Today);
        var outside = selected < DateOnly.FromDateTime(from) || selected >= DateOnly.FromDateTime(to);
        if (events.Count == 0) dayList.Children.Add(Wrapped(Loc.T(outside ? "agendaOutside" : "agendaNoEvents"), 11, muted: true));
        foreach (var item in events) dayList.Children.Add(Row(item));
    }

    FrameworkElement Row(AgendaEvent item)
    {
        var line = new Grid { Margin = new Thickness(0, 0, 0, 6) };
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var time = Wrapped(CalendarWidget.TimeLabel(item), 10.5, muted: true);
        time.Margin = new Thickness(0, 0, 10, 0);
        var what = Wrapped(CalendarWidget.Label(item), 11);
        Grid.SetColumn(what, 1);
        line.Children.Add(time);
        line.Children.Add(what);
        return line;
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

    void FillAgenda()
    {
        agendaStatus.Text = widget.Status;
        agendaStatus.Visibility = widget.Status.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        var linked = widget.Linked;
        link.Visibility = linked ? Visibility.Collapsed : Visibility.Visible;
        refresh.Visibility = change.Visibility = off.Visibility = linked ? Visibility.Visible : Visibility.Collapsed;
    }

    void Edit()
    {
        address.Text = "";
        invalid.Visibility = Visibility.Collapsed;
        editor.Visibility = Visibility.Visible;
        address.Focus();
    }

    void Save()
    {
        if (Agenda.Address(address.Text) is not { } url)
        {
            invalid.Visibility = Visibility.Visible;
            return;
        }
        widget.SetAddress(url);
        address.Text = "";
        invalid.Visibility = Visibility.Collapsed;
        editor.Visibility = Visibility.Collapsed;
        change.Focus();
    }

    void Disconnect()
    {
        editor.Visibility = Visibility.Collapsed;
        widget.SetAddress(null);
        link.Focus();
    }

    static string DaysLeft(DateOnly date) => (date.DayNumber - Today.DayNumber) switch
    {
        0 => Loc.T("calendarDaysToday"),
        1 => Loc.T("calendarDaysTomorrow"),
        var days => Loc.F("calendarDaysLeft", days)
    };
}
