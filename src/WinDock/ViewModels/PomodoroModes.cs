using CommunityToolkit.Mvvm.ComponentModel;
using WinDock.Models;
using WinDock.Services;

namespace WinDock.ViewModels;

public sealed record ModeSegment(double Width, System.Windows.Media.Brush Fill);

public sealed record ModeCard(string Title, string Tag, string Legend, string Detail, IReadOnlyList<ModeSegment> Segments, bool Selected, Action Pick);

public sealed class PomodoroModes : ObservableObject
{
    const double BarWidth = 290, ExampleExtraMinutes = 8;

    static readonly System.Windows.Media.Brush FocusFill = Frozen("#FFB547"), ExtraFill = Frozen("#FFD98A"),
        BreakFill = Frozen("#3DDC97"), BonusFill = Frozen("#9AEBC8");

    readonly WidgetSpec spec;
    readonly Action changed;

    public PomodoroModes(WidgetSpec spec, Action changed)
    {
        this.spec = spec;
        this.changed = changed;
        Cards = Build();
    }

    public IReadOnlyList<ModeCard> Cards { get; private set; }

    public void Refresh()
    {
        Cards = Build();
        OnPropertyChanged(nameof(Cards));
    }

    void Select(string mode)
    {
        if ((spec.Mode ?? "") == mode) return;
        spec.Mode = mode.Length == 0 ? null : mode;
        changed();
        Refresh();
    }

    IReadOnlyList<ModeCard> Build()
    {
        double Read(string key) => WidgetOptions.Read(spec, key);
        var focus = Read(WidgetSpec.MinutesKey);
        var rest = Read("shortBreak");
        var bonus = ExampleExtraMinutes * Read("bonus") / 100;
        static string Time(double minutes) => WidgetTile.Clock(TimeSpan.FromMinutes(minutes));
        var smart = spec.Mode == WidgetSpec.PomodoroSmart;
        return
        [
            new(Loc.T("pomodoroTitleClassic"), Loc.T("pomodoroTagClassic"),
                Loc.F("pomodoroLegendClassic", Time(focus), Time(rest)),
                Loc.F("pomodoroClassicHint", (int)focus, (int)rest, (int)Read("longBreak"), (int)Read("rounds")),
                Segments((focus, FocusFill), (rest, BreakFill)), !smart, () => Select("")),
            new(Loc.T("pomodoroTitleSmart"), Loc.T("pomodoroTagSmart"),
                Loc.F("pomodoroLegendSmart", Time(focus), Time(ExampleExtraMinutes), Time(rest), Time(bonus)),
                Loc.F("pomodoroSmartHint", (int)Read("idle"), (int)Read("bonus"), Time(bonus)),
                Segments((focus, FocusFill), (ExampleExtraMinutes, ExtraFill), (rest, BreakFill), (bonus, BonusFill)), smart, () => Select(WidgetSpec.PomodoroSmart))
        ];
    }

    static List<ModeSegment> Segments(params (double Minutes, System.Windows.Media.Brush Fill)[] parts)
    {
        var total = parts.Sum(p => p.Minutes);
        return [.. parts.Where(p => p.Minutes > 0).Select(p => new ModeSegment(Math.Max(4, BarWidth * p.Minutes / total), p.Fill))];
    }

    static System.Windows.Media.Brush Frozen(string hex)
    {
        var brush = (System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFromString(hex)!;
        brush.Freeze();
        return brush;
    }
}
