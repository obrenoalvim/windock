using CommunityToolkit.Mvvm.ComponentModel;
using WinDock.Models;
using WinDock.Services;

namespace WinDock.ViewModels;

public sealed class WidgetSettings : ObservableObject
{
    readonly WidgetSpec spec;
    readonly Action changed;

    public WidgetSettings(WidgetSpec spec, Action changed)
    {
        this.spec = spec;
        this.changed = changed;
        Modes = spec.Kind == WidgetSpec.Pomodoro ? new PomodoroModes(spec, OnModeChanged) : null;
        Rows = BuildRows();
    }

    public static bool Has(WidgetSpec spec) => spec.Kind == WidgetSpec.Pomodoro || WidgetOptions.For(spec.Kind).Any();

    public string Title => Loc.T("widget_" + spec.Kind).ToUpperInvariant();
    public string Note => Loc.T("widgetSettingsNote");
    public PomodoroModes? Modes { get; }
    public bool HasModes => Modes is not null;
    public IReadOnlyList<OptionRow> Rows { get; private set; }

    IReadOnlyList<OptionRow> BuildRows() =>
        [.. WidgetOptions.For(spec.Kind).Where(o => o.Mode is null || o.Mode == spec.Mode).Select(o => new OptionRow(o, spec, OnOptionChanged))];

    void OnModeChanged()
    {
        Rows = BuildRows();
        OnPropertyChanged(nameof(Rows));
        changed();
    }

    void OnOptionChanged()
    {
        Modes?.Refresh();
        changed();
    }
}
