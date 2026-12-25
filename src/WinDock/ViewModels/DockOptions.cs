using System.Runtime.CompilerServices;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using WinDock.Models;
using WinDock.Services;

namespace WinDock.ViewModels;

public sealed class DockOptions : ObservableObject
{
    readonly Settings settings;
    readonly DispatcherTimer save = new() { Interval = TimeSpan.FromMilliseconds(400) };

    public DockOptions(Settings settings)
    {
        this.settings = settings;
        save.Tick += (_, _) =>
        {
            save.Stop();
            settings.Save();
        };
    }

    DockSettings D => settings.Dock;

    public event Action<string>? Changed;

    public bool Enabled { get => D.Enabled; set => Set(() => D.Enabled = value); }
    public bool ReplaceTaskbar { get => D.ReplaceTaskbar; set => Set(() => D.ReplaceTaskbar = value); }
    public bool AutoHide { get => D.AutoHide; set => Set(() => D.AutoHide = value, nameof(CanReserve)); }
    public bool Reserve { get => D.Reserve; set => Set(() => D.Reserve = value); }
    public bool FollowWindows { get => D.FollowWindows; set => Set(() => D.FollowWindows = value); }
    public bool SyncTaskbar { get => settings.SyncTaskbar; set => Set(() => settings.SyncTaskbar = value); }
    public double Magnification { get => D.Magnification; set => Set(() => D.Magnification = Math.Round(value, 2)); }
    public double LensWidth { get => D.LensWidth; set => Set(() => D.LensWidth = Math.Round(value, 2)); }
    public double IconSize { get => D.IconSize; set => Set(() => D.IconSize = Math.Round(value)); }
    public string Lens { get => D.Lens; set => Set(() => D.Lens = value, nameof(LensNone), nameof(LensScale), nameof(LensMagnify)); }
    public string Edge
    {
        get => D.Edge;
        set
        {
            Set(() => D.Edge = value, nameof(EdgeBottom), nameof(EdgeTop), nameof(EdgeLeft));
            OnPropertyChanged(nameof(EdgeRight));
        }
    }
    public string Theme
    {
        get => D.Theme;
        set => Set(() =>
        {
            if (value == DockTheme.CustomId && D.Theme != value && D.Custom.From is null)
            {
                D.Custom.From = D.Theme;
                D.Custom.CopyFrom(DockTheme.Find(D.Theme));
            }
            D.Theme = value;
        });
    }
    public CustomTheme Custom => D.Custom;
    public int CustomTransparency { get => D.Custom.Transparency; set => EditCustom(() => D.Custom.Transparency = value); }
    public double CustomStrokeWidth { get => D.Custom.StrokeWidth; set => EditCustom(() => D.Custom.StrokeWidth = Math.Round(value, 1)); }
    public double CustomCorner { get => D.Custom.Corner; set => EditCustom(() => D.Custom.Corner = Math.Round(value, 2)); }
    public string CustomTop { get => Draft(D.Custom.Top); set => EditColor(value, hex => D.Custom.Top = hex); }
    public string CustomBottom { get => Draft(D.Custom.Bottom); set => EditColor(value, hex => D.Custom.Bottom = hex); }
    public string CustomStroke { get => Draft(D.Custom.Stroke); set => EditColor(value, hex => D.Custom.Stroke = hex); }
    public string CustomIndicator { get => Draft(D.Custom.Indicator); set => EditColor(value, hex => D.Custom.Indicator = hex); }
    public Brush CustomTopBrush => Solid(D.Custom.Top);
    public Brush CustomBottomBrush => Solid(D.Custom.Bottom);
    public Brush CustomStrokeBrush => Solid(D.Custom.Stroke);
    public Brush CustomIndicatorBrush => Solid(D.Custom.Indicator);

    static readonly string[] CustomNames =
    [
        nameof(CustomTransparency), nameof(CustomStrokeWidth), nameof(CustomCorner), nameof(CustomTop), nameof(CustomBottom),
        nameof(CustomStroke), nameof(CustomIndicator), nameof(CustomTopBrush), nameof(CustomBottomBrush), nameof(CustomStrokeBrush), nameof(CustomIndicatorBrush)
    ];

    readonly Dictionary<string, string> drafts = [];

    public void PasteCustom(CustomTheme theme)
    {
        drafts.Clear();
        EditCustom(() => D.Custom.CopyFrom(theme));
    }

    public void ResetCustom()
    {
        drafts.Clear();
        EditCustom(() => D.Custom.CopyFrom(DockTheme.Find(D.Custom.From)));
    }

    string Draft(string saved, [CallerMemberName] string name = "") => drafts.GetValueOrDefault(name, saved);

    void EditColor(string text, Action<string> apply, [CallerMemberName] string name = "")
    {
        if (CustomTheme.Normalize(text) is not { } hex)
        {
            drafts[name] = text;
            return;
        }
        drafts.Remove(name);
        EditCustom(() => apply(hex));
    }

    void EditCustom(Action edit)
    {
        Set(edit, name: nameof(Theme));
        foreach (var name in CustomNames) OnPropertyChanged(name);
    }

    static Brush Solid(string hex)
    {
        var brush = new SolidColorBrush(WidgetLooks.Hex(hex));
        brush.Freeze();
        return brush;
    }
    public string IconStyle { get => D.IconStyle; set => Set(() => D.IconStyle = value); }
    public string WidgetLook { get => D.WidgetLook; set => Set(() => D.WidgetLook = value); }
    public string? Screen { get => D.Screen; set => Set(() => D.Screen = value); }
    public bool AllScreens { get => D.AllScreens; set => Set(() => D.AllScreens = value); }
    public bool CompactWidgets { get => D.CompactWidgets; set => Set(() => D.CompactWidgets = value); }
    public bool PerScreen { get => D.PerScreen; set => Set(() => D.PerScreen = value); }
    public bool Sound { get => D.Sound; set => Set(() => D.Sound = value); }
    public bool CheckUpdates { get => settings.CheckUpdates; set => Set(() => settings.CheckUpdates = value); }

    string? newVersion;

    public string? NewVersion
    {
        get => newVersion;
        set
        {
            newVersion = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasUpdate));
            OnPropertyChanged(nameof(UpdateText));
        }
    }

    public bool HasUpdate => NewVersion is not null;
    public string UpdateText => NewVersion is null ? "" : Loc.F("updateDownload", NewVersion);
    public Dictionary<string, string> ScreenEnvironments => D.ScreenEnvironments;

    public void SetScreenEnvironment(string screen, string id) => Set(() => D.ScreenEnvironments[screen] = id, name: nameof(ScreenEnvironments));

    public bool CanReserve => !AutoHide;

    public void Retemplate() => Changed?.Invoke(nameof(CompactWidgets));

    public bool StartWithWindows
    {
        get => Autostart.Enabled;
        set
        {
            Autostart.Enabled = value;
            OnPropertyChanged();
        }
    }

    public bool LensNone { get => Lens == DockSettings.LensNone; set { if (value) Lens = DockSettings.LensNone; else OnPropertyChanged(); } }
    public bool LensScale { get => Lens == DockSettings.LensScale; set { if (value) Lens = DockSettings.LensScale; else OnPropertyChanged(); } }
    public bool LensMagnify { get => Lens == DockSettings.LensMagnify; set { if (value) Lens = DockSettings.LensMagnify; else OnPropertyChanged(); } }
    public bool EdgeBottom { get => Edge == DockSettings.EdgeBottom; set { if (value) Edge = DockSettings.EdgeBottom; else OnPropertyChanged(); } }
    public bool EdgeTop { get => Edge == DockSettings.EdgeTop; set { if (value) Edge = DockSettings.EdgeTop; else OnPropertyChanged(); } }
    public bool EdgeLeft { get => Edge == DockSettings.EdgeLeft; set { if (value) Edge = DockSettings.EdgeLeft; else OnPropertyChanged(); } }
    public bool EdgeRight { get => Edge == DockSettings.EdgeRight; set { if (value) Edge = DockSettings.EdgeRight; else OnPropertyChanged(); } }

    void Set(Action apply, string also1 = "", string also2 = "", string also3 = "", [CallerMemberName] string name = "")
    {
        apply();
        D.Clamp();
        save.Stop();
        save.Start();
        OnPropertyChanged(name);
        foreach (var other in new[] { also1, also2, also3 }.Where(o => o.Length > 0)) OnPropertyChanged(other);
        Changed?.Invoke(name);
    }

    public void Flush()
    {
        if (!save.IsEnabled) return;
        save.Stop();
        settings.Save();
    }
}
