using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;
using Forms = System.Windows.Forms;

namespace WinDock.Views;

public partial class DockWindow : Window
{
    const int EdgeGap = 6;
    const int SideRoom = 300;
    const int AbmNew = 0, AbmRemove = 1, AbmQueryPos = 2, AbmSetPos = 3, AbeLeft = 0, AbeTop = 1, AbeRight = 2, AbeBottom = 3, AbnPosChanged = 1;
    const int WmDisplayChange = 0x7E;

    static readonly Color Amber = Color.FromRgb(0xFF, 0xB5, 0x47);

    readonly DockViewModel vm;
    readonly Action openSettings;
    readonly string screenName;
    readonly DispatcherTimer poll = new() { Interval = TimeSpan.FromMilliseconds(100) };
    readonly DispatcherTimer hover = new() { Interval = TimeSpan.FromMilliseconds(450) };
    readonly DispatcherTimer closePreview = new() { Interval = TimeSpan.FromMilliseconds(350) };
    readonly SolidColorBrush accent = new(Amber);
    readonly GradientStop glowStop = new(Color.FromArgb(0x40, 0xFF, 0xB5, 0x47), 0);
    readonly RadialGradientBrush glow;
    readonly Dictionary<string, object> colorful;

    LensPanel? panel;
    nint hwnd;
    int taskbarCreated, appBarMessage, shellHook;
    bool appBar;
    DockEdge appBarEdge;
    Native.Rect? reserved;
    bool fullscreen, concealed, menuOpen;
    int away, peekAway, revealOrder;
    double fit = 1;
    DateTime revealBurst, lastWheel, lastVolumeClick;
    FrameworkElement? hovered;
    PreviewWindow? preview;
    Flyout? flyout;
    (object Item, Type Kind)? flyoutKey, closedKey;
    DateTime closedAt, menuClosedAt;
    FrameworkElement? pressedElement;
    DockTile? pressed;
    Point pressAt;
    bool dragging, dragOut;
    string? dragHint;
    UninstallWidget? overBin;
    Action? undo;
    readonly DispatcherTimer toastTimer = new() { Interval = TimeSpan.FromSeconds(6) };
    readonly DispatcherTimer nag = new() { Interval = TimeSpan.FromSeconds(4) };
    readonly DispatcherTimer spring = new() { Interval = TimeSpan.FromMilliseconds(700) };
    const int MaxNags = 5;
    int nags;
    AppTile? springApp;
    bool keyboard;
    DockTile? keyTile;
    nint returnTo;
    FrameworkElement? menuAnchor;

    public DockWindow(DockViewModel vm, Action openSettings, string screenName)
    {
        this.vm = vm;
        this.openSettings = openSettings;
        this.screenName = screenName;
        InitializeComponent();
        colorful = WidgetLooks.Keys.ToDictionary(k => k, k => Resources[k]);
        var selector = (FaceSelector)Resources["Faces"];
        selector.On = vm.Options.CompactWidgets;
        selector.Vertical = Vertical;
        DataContext = vm;

        glow = new RadialGradientBrush
        {
            Center = new Point(0.5, 1.25),
            GradientOrigin = new Point(0.5, 1.25),
            RadiusX = 0.55,
            RadiusY = 1.3,
            GradientStops = [glowStop, new GradientStop(Colors.Transparent, 1)]
        };

        vm.Layout += OnLayout;
        vm.Switched += OnSwitched;
        vm.Main.Arranged += OnArranged;
        vm.Options.Changed += OnOption;
        vm.Tracker.Changed += CheckFullscreen;
        vm.Tracker.Reshaped += CheckFullscreen;
        vm.SetOffScreen(this, false);
        SystemParameters.StaticPropertyChanged += OnSystemParameter;
        poll.Tick += (_, _) => Poll();
        hover.Tick += (_, _) =>
        {
            hover.Stop();
            if (hovered is { DataContext: AppTile { IsRunning: true } app } element) ShowPreview(app, element);
        };
        closePreview.Tick += (_, _) =>
        {
            closePreview.Stop();
            preview?.Hide();
        };
        vm.Tracker.Flagged += OnFlagged;
        nag.Tick += (_, _) => Nag();
        spring.Tick += (_, _) =>
        {
            spring.Stop();
            if (springApp is { IsRunning: true } app) WindowTracker.Activate(app.Windows[0].Handle);
        };
        Deactivated += (_, _) =>
        {
            if (!menuOpen) Leave(restore: false);
        };
        Activated += (_, _) =>
        {
            if (keyboard) FocusRing.Focus();
        };
        PreviewKeyDown += OnKeyboardKey;
        DragOver += OnDragOver;
        DragLeave += (_, _) =>
        {
            HideName();
            Spring(null);
        };
        Drop += OnDrop;
        PreviewMouseUp += (_, e) =>
        {
            if (DateTime.Now - menuClosedAt > TimeSpan.FromMilliseconds(400) || dragging) return;
            e.Handled = true;
            if (pressedElement is { } element) element.Opacity = 1;
            pressed = null;
        };
        toastTimer.Tick += (_, _) => HideToast();
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(Resize, DispatcherPriority.Loaded);
        ApplyAccent(false);
        poll.Start();
    }

    void OnLayout() => Dispatcher.BeginInvoke(Resize, DispatcherPriority.Loaded);

    void OnSystemParameter(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.WorkArea)) Dispatcher.BeginInvoke(Place, DispatcherPriority.Background);
    }

    double IconSize => Math.Round(vm.Options.IconSize * fit);
    double Gap => Math.Round(IconSize * 0.17);
    Thickness Inset => DockGeometry.Inset(Edge, IconSize);
    double BarHeight => IconSize + Math.Round(IconSize * 0.2) + Math.Round(IconSize * 0.27);
    DockEdge Edge => DockGeometry.EdgeOf(vm.Options.Edge);
    bool Vertical => DockGeometry.Vertical(Edge);

    double ContentEdge()
    {
        if (panel is null) return DockGeometry.Inward(Edge) > 0 ? BarHeight : (Vertical ? Width : Height) - BarHeight;
        var inner = DockGeometry.InnerSide(Edge, panel.Bar);
        return DockGeometry.Across(Edge, panel.TranslatePoint(Vertical ? new Point(inner, 0) : new Point(0, inner), Root));
    }

    double ScreenEdge() => DockGeometry.Across(Edge, Root.PointToScreen(Vertical ? new Point(ContentEdge(), 0) : new Point(0, ContentEdge())));

    Rect ContentLine() => Vertical ? new Rect(ContentEdge(), 0, 0, ActualHeight) : new Rect(0, ContentEdge(), ActualWidth, 0);

    void PlaceBeside(FrameworkElement overlay, Rect target, double gap) => PlaceBeside(Edge, overlay, target, gap);

    public static void Follow(DockEdge edge, FrameworkElement overlay, Rect target, double gap)
    {
        if (overlay.Visibility == Visibility.Visible) PlaceBeside(edge, overlay, target, gap);
    }

    static void PlaceBeside(DockEdge edge, FrameworkElement overlay, Rect target, double gap)
    {
        overlay.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var at = DockGeometry.Beside(edge, target, overlay.DesiredSize, gap);
        Canvas.SetLeft(overlay, Math.Round(at.X));
        Canvas.SetTop(overlay, Math.Round(at.Y));
    }

    static Native.Rect ToNative(System.Drawing.Rectangle r) => new() { Left = r.Left, Top = r.Top, Right = r.Right, Bottom = r.Bottom };

    static System.Drawing.Rectangle ToRectangle(Native.Rect r) => System.Drawing.Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        hwnd = new WindowInteropHelper(this).Handle;
        var ex = (long)Native.GetWindowLongPtr(hwnd, Native.GWL_EXSTYLE);
        Native.SetWindowLongPtr(hwnd, Native.GWL_EXSTYLE, (nint)(ex | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE));
        HwndSource.FromHwnd(hwnd)?.AddHook(WndProc);
        taskbarCreated = Native.RegisterWindowMessage("TaskbarCreated");
        appBarMessage = Native.RegisterWindowMessage("WinDock.AppBar");
        shellHook = Native.RegisterWindowMessage("SHELLHOOK");
        Native.RegisterShellHookWindow(hwnd);
    }

    void OnPanelLoaded(object sender, RoutedEventArgs e)
    {
        panel = (LensPanel)sender;
        panel.Arranged += (_, _) =>
        {
            PlaceName();
            PlaceRing();
            if (keyboard && Position() < 0) Dispatcher.BeginInvoke(Resume, DispatcherPriority.Background);
        };
        ApplyOptions();
    }

    void ApplySizes()
    {
        if (panel is null) return;
        Resources["IconSize"] = IconSize;
        Resources["WideSize"] = IconSize * 2 + Gap;
        Resources["WiderSize"] = IconSize * 3 + Gap * 2;
        panel.Gap = Gap;
        panel.Inset = Inset;
        panel.Corner = Math.Round(BarHeight * Theme.Corner);
        panel.Radius = vm.Options.LensWidth * (IconSize + Gap);
    }

    public void ApplyOptions()
    {
        if (panel is null) return;
        var o = vm.Options;
        ApplySizes();
        panel.Magnification = o.Magnification;
        panel.Mode = o.Lens switch
        {
            DockSettings.LensNone => LensMode.None,
            DockSettings.LensScale => LensMode.Scale,
            _ => LensMode.Magnify
        };
        var moved = panel.Edge != Edge;
        panel.Edge = Edge;
        Strip.Margin = DockGeometry.Margin(Edge, EdgeGap);
        NameText.MaxWidth = ToastText.MaxWidth = Vertical ? SideRoom - 110 : double.PositiveInfinity;
        NameText.TextTrimming = ToastText.TextTrimming = TextTrimming.CharacterEllipsis;
        var faces = (FaceSelector)Resources["Faces"];
        if (faces.Vertical != Vertical)
        {
            faces.Vertical = Vertical;
            Retemplate(faces);
        }
        ApplyTheme();
        if (appBar && appBarEdge != Edge) Reserve(false);
        Reserve(o.Reserve && !o.AutoHide);
        ApplyShell();
        if ((moved || !o.AutoHide) && concealed) Reveal();
        if (o.AutoHide) poll.Start();
        if (moved) Dispatcher.BeginInvoke(Resize, DispatcherPriority.Loaded);
        Resize();
    }

    void ApplyShell()
    {
        if (vm.Options.ReplaceTaskbar && vm.Options.Enabled) vm.Shell.HideTaskbar();
        else vm.Shell.ShowTaskbar();
    }

    void ApplyTheme()
    {
        if (panel is null) return;
        var theme = Theme;
        var dark = theme.Dark;
        glow.Center = DockGeometry.Glow(Edge);
        glow.GradientOrigin = glow.Center;
        (glow.RadiusX, glow.RadiusY) = Vertical ? (1.3, 0.55) : (0.55, 1.3);
        panel.BarBrush = Gradient(theme.BarTop, theme.BarBottom);
        panel.BarStroke = theme.Stroke is { } stroke ? Brush(stroke) : null;
        panel.StrokeWidth = theme.StrokeWidth;
        panel.ShadowBrush = theme.Shadow is { } shadow ? Brush(shadow) : null;
        var indicator = Brush(theme.Indicator ?? (dark ? "#E6FFFFFF" : "#B3000000"));
        panel.IndicatorBrush = indicator;
        FocusRing.BorderBrush = indicator;
        panel.FocusBrush = accent;
        panel.GlowBrush = glow;
        Resources["DockLine"] = Brush(theme.Line);
        Resources["DotIdle"] = Brush(theme.DotIdle);
        Resources["TileFace"] = Brush(theme.TileFace);
        Resources["DockInk"] = Brush(theme.Ink);
        Resources["DockMuted"] = Brush(theme.Muted);
        Resources["DockAlert"] = new SolidColorBrush(WidgetLooks.AlertPlate(WidgetLooks.Hex(theme.Ink)));
        NameTag.Background = Brush(dark ? "#EB1E2029" : "#F5FFFFFF");
        NameTag.BorderBrush = Brush(dark ? "#26FFFFFF" : "#1F000000");
        NameText.Foreground = Brush(dark ? "#F4EFE7" : "#1B1D24");
        ApplyWidgetLook();
    }

    void ApplyWidgetLook() =>
        WidgetLooks.Apply(Resources, colorful, vm.Options.WidgetLook, Theme, vm.Active?.Accent.Color ?? Amber);

    void ApplyAccent(bool animate)
    {
        var color = vm.Active?.Accent.Color ?? Amber;
        var soft = Color.FromArgb(0x48, color.R, color.G, color.B);
        if (vm.Options.WidgetLook == WidgetLooks.Accent) ApplyWidgetLook();
        if (!animate)
        {
            accent.Color = color;
            glowStop.Color = soft;
            return;
        }
        var time = TimeSpan.FromMilliseconds(450);
        accent.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(color, time));
        glowStop.BeginAnimation(GradientStop.ColorProperty, new ColorAnimation(soft, time));
    }

    void OnOption(string name)
    {
        if (name == nameof(DockOptions.CompactWidgets))
        {
            var faces = (FaceSelector)Resources["Faces"];
            faces.On = vm.Options.CompactWidgets;
            Retemplate(faces);
            return;
        }
        if (name is nameof(DockOptions.Enabled) or nameof(DockOptions.AllScreens) or nameof(DockOptions.Screen)
            or nameof(DockOptions.FollowWindows) or nameof(DockOptions.SyncTaskbar) or nameof(DockOptions.CheckUpdates)) return;
        ApplyOptions();
    }

    void Retemplate(FaceSelector faces)
    {
        Strip.ItemTemplateSelector = null;
        Strip.ItemTemplateSelector = faces;
        Dispatcher.BeginInvoke(Resize, DispatcherPriority.Loaded);
    }

    void Resize()
    {
        if (panel is null) return;
        var screen = TargetScreen();
        var room = (Vertical ? screen.Bounds.Height : screen.Bounds.Width) / ScaleOf(screen);
        var allowance = LensMath.Allowance(vm.Options.Magnification, panel.Radius, IconSize);
        var target = Math.Clamp(fit * (room - 2 * allowance - 60) / Math.Max(1, panel.BaseLength), 0.45, 1);
        if (Math.Abs(target - fit) > 0.03)
        {
            fit = target;
            ApplySizes();
            Dispatcher.BeginInvoke(Resize, DispatcherPriority.Loaded);
            return;
        }

        var headroom = IconSize * (vm.Options.Magnification - 1) + 48;
        var thickness = Math.Ceiling(headroom + BarHeight + EdgeGap);
        var length = Math.Ceiling(Math.Max(360, panel.BaseLength + 2 * allowance + 60));
        (Width, Height) = Vertical ? (thickness + SideRoom, Math.Min(length, Math.Floor(room))) : (length, thickness);
        if (appBar) SetBarPos();
        Place();
        Dispatcher.BeginInvoke(() => Follow(Edge, Toast, ContentLine(), 10), DispatcherPriority.Loaded);
    }

    Forms.Screen TargetScreen() =>
        Forms.Screen.AllScreens.FirstOrDefault(s => s.DeviceName == screenName) ?? Forms.Screen.PrimaryScreen ?? Forms.Screen.AllScreens[0];

    static double ScaleOf(Forms.Screen screen) =>
        Native.DpiScale(Native.MonitorFromPoint(new Native.Point { X = screen.Bounds.Left + screen.Bounds.Width / 2, Y = screen.Bounds.Top + screen.Bounds.Height / 2 }, 2));

    void Place()
    {
        if (hwnd == 0) return;
        var screen = TargetScreen();
        var scale = ScaleOf(screen);
        var side = DockGeometry.ScreenSide(Edge, reserved is { } r ? ToRectangle(r) : screen.WorkingArea);
        var at = DockGeometry.Window(Edge, screen.Bounds, side, Width, Height, scale);
        Native.SetWindowPos(hwnd, Native.HWND_TOPMOST, at.X, at.Y, at.Width, at.Height, Native.SWP_NOACTIVATE);
    }

    void Reserve(bool on)
    {
        if (hwnd == 0) return;
        if (on && !appBar)
        {
            var data = BarData();
            data.CallbackMessage = appBarMessage;
            Native.SHAppBarMessage(AbmNew, ref data);
            appBar = true;
            appBarEdge = Edge;
        }
        else if (!on && appBar)
        {
            var data = BarData();
            Native.SHAppBarMessage(AbmRemove, ref data);
            appBar = false;
            reserved = null;
            return;
        }
        if (on) SetBarPos();
    }

    void SetBarPos(bool force = false)
    {
        var screen = TargetScreen();
        var height = DockGeometry.AppBarHeight(BarHeight, EdgeGap, ScaleOf(screen));
        if (!force && reserved is { } r && DockGeometry.AppBarFits(Edge, ToRectangle(r), screen.Bounds, height)) return;
        var data = BarData();
        data.Edge = Edge switch { DockEdge.Left => AbeLeft, DockEdge.Top => AbeTop, DockEdge.Right => AbeRight, _ => AbeBottom };
        data.Bounds = ToNative(DockGeometry.ProposedAppBar(Edge, screen.Bounds, height));
        Native.SHAppBarMessage(AbmQueryPos, ref data);
        data.Bounds = ToNative(DockGeometry.SettledAppBar(Edge, ToRectangle(data.Bounds), height));
        Native.SHAppBarMessage(AbmSetPos, ref data);
        reserved = data.Bounds;
    }

    Native.AppBarData BarData() => new() { Size = Marshal.SizeOf<Native.AppBarData>(), Window = hwnd };

    nint WndProc(nint h, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg == taskbarCreated)
        {
            appBar = false;
            reserved = null;
            Dispatcher.BeginInvoke(() =>
            {
                if (vm.Options.Enabled) ApplyOptions();
            }, DispatcherPriority.Background);
        }
        else if (msg == appBarMessage && (int)wParam == AbnPosChanged && appBar)
        {
            SetBarPos(force: true);
            Place();
        }
        else if (msg == WmDisplayChange) Dispatcher.BeginInvoke(Resize, DispatcherPriority.Background);
        else if (msg == shellHook && (int)wParam == Native.HSHELL_FLASH) vm.Tracker.Flag(lParam);
        return 0;
    }

    void OnFlagged(nint window)
    {
        nags = 0;
        Nag();
        nag.Start();
        if (!concealed) return;
        Reveal();
        away = -18;
    }

    void Nag()
    {
        var asking = DockViewModel.Apps(vm.Tiles).Where(t => t.Windows.Any(w => vm.Tracker.WantsAttention(w.Handle)))
            .Select(t => DockViewModel.Holder(vm.Tiles, t)).Distinct().ToList();
        if (asking.Count == 0 || nags++ >= MaxNags)
        {
            nag.Stop();
            return;
        }
        foreach (var tile in asking)
            if (ElementOf(tile) is { } element) Bounce(element);
    }

    void Spring(AppTile? app)
    {
        if (app is { IsRunning: false }) app = null;
        if (app == springApp) return;
        springApp = app;
        spring.Stop();
        if (app is not null) spring.Start();
    }

    void OnPanelMove(object sender, MouseEventArgs e)
    {
        if (panel is null) return;
        if (!dragging) panel.Pointer = DockGeometry.Along(Edge, e.GetPosition(panel));
        if (pressed is null || pressedElement is null || e.LeftButton != MouseButtonState.Pressed) return;
        var at = e.GetPosition(Root);
        if (!dragging)
        {
            if (Math.Abs(at.X - pressAt.X) < 7 && Math.Abs(at.Y - pressAt.Y) < 7) return;
            StartDrag();
        }
        var shift = Shift(pressedElement);
        var moved = DockGeometry.Drag(Edge, at - pressAt);
        (shift.X, shift.Y) = (moved.X, moved.Y);
        var away = (DockGeometry.Across(Edge, at) - ContentEdge()) * DockGeometry.Inward(Edge);
        if (pressed is ShelfWidget { Count: > 0 } shelf && away > IconSize * 0.5)
        {
            PullFromShelf(shelf, pressedElement);
            return;
        }
        dragOut = pressed is AppTile { IsPinned: true } && away > IconSize * 0.9;
        overBin = !dragOut && pressed is AppTile { IsFolder: false } ? BinAt(at) : null;
        var hint = dragOut ? "dropToUnpin" : overBin is not null ? "dropToUninstall" : null;
        if (hint != dragHint)
        {
            dragHint = hint;
            pressedElement.Opacity = hint is null ? 0.9 : 0.45;
            if (hint is null) HideName();
            else ShowName(Loc.T(hint));
        }
        if (hint is not null) PlaceName();
    }

    void PullFromShelf(ShelfWidget shelf, FrameworkElement element)
    {
        EndDrag(null);
        shelf.Prune();
        if (shelf.Files.Count > 0) DragDrop.DoDragDrop(element, ShelfPanel.Data(shelf.Files), DragDropEffects.Copy | DragDropEffects.Link);
    }

    UninstallWidget? BinAt(Point at) => DropWidgetAt(at) as UninstallWidget;

    WidgetTile? DropWidgetAt(Point at) =>
        vm.Tiles.OfType<WidgetTile>().Where(w => w is UninstallWidget or ConvertWidget or ShelfWidget)
            .FirstOrDefault(w => Strip.ItemContainerGenerator.ContainerFromItem(w) is FrameworkElement box
                                 && new Rect(box.TranslatePoint(new Point(), Root), box.RenderSize).Contains(at));

    async void Convert(ConvertWidget widget, IReadOnlyList<string> files)
    {
        try
        {
            var probed = await Task.Run(() => files.Where(File.Exists).Select(f => (File: f, Info: Converter.Probe(f))).ToList());
            var known = probed.Where(p => p.Info.Kind != MediaKind.Unknown).ToList();
            var unknown = files.Except(known.Select(p => p.File)).Select(Path.GetFileName).ToList();
            if (unknown.Count > 0) vm.Main.Notify(Loc.F("convertUnsupported", string.Join(", ", unknown)));
            var groups = known.GroupBy(p => p.Info.Kind).ToList();
            if (groups.Count == 0) return;
            var menu = new ContextMenu();
            foreach (var group in groups)
            {
                if (menu.Items.Count > 0) menu.Items.Add(new Separator());
                var title = groups.Count > 1 || group.Count() > 1 ? $"{Loc.T("convertKind_" + group.Key)} ({group.Count()})" : Loc.T("convertTo");
                menu.Items.Add(new MenuItem { Header = title, IsEnabled = false });
                var targets = Converter.Targets.Where(t => group.Any(p => Converter.TargetsFor(group.Key, p.File).Contains(t))).ToList();
                foreach (var target in targets.Where(t => Converter.Has(t.Engine)))
                {
                    var jobs = group.Where(p => Converter.TargetsFor(group.Key, p.File).Contains(target)).Select(p => new ConvertJob(p.File, target, p.Info.Duration)).ToList();
                    menu.Items.Add(Item(target.Label, () => _ = widget.Add(jobs)));
                }
                foreach (var engine in targets.Select(t => t.Engine).Distinct().Where(e => !Converter.Has(e) && e != ConvertEngine.PdfText))
                    menu.Items.Add(Item(Loc.T("convertInstall_" + engine), () => Converter.Install(engine)));
            }
            Open(menu);
        }
        catch (Exception e)
        {
            vm.Main.Notify($"{Loc.F("convertFailed", string.Join(", ", files.Select(Path.GetFileName)))}: {e.Message}");
            throw;
        }
    }

    async void Uninstall(UninstallWidget bin, IReadOnlyList<UninstallRequest> requests)
    {
        try
        {
            await bin.Add(requests, ConfirmUninstall);
        }
        catch (Exception e)
        {
            vm.Main.Notify($"{Loc.F("uninstallFailed", string.Join(", ", requests.Select(r => r.Label)))}: {e.Message}");
            throw;
        }
    }

    UninstallRequest Request(AppTile app) =>
        new(app.RevealPath, app.AppId ?? app.Pin?.AppId, app.Name, () =>
        {
            if (app.IsPinned) vm.Unpin(app, vm.IsAlwaysPinned(app));
        });

    bool ConfirmUninstall(IReadOnlyList<UninstallJob> jobs)
    {
        const int shown = 8;
        var lines = new List<string>();
        if (jobs is [{ IsTrash: true } trash])
        {
            lines.Add(Loc.F("uninstallTrashAsk", trash.Name));
            lines.Add("");
            lines.AddRange(trash.Leftovers.Take(shown).Select(l => "• " + l));
            if (trash.Leftovers.Count > shown) lines.Add(Loc.F("uninstallMore", trash.Leftovers.Count - shown));
        }
        else if (jobs is [{ App: { } single } job])
        {
            lines.Add(Loc.F("uninstallAsk", single.Name));
            if (single.Publisher is { Length: > 0 } publisher) lines.Add(publisher);
            if (job.Leftovers.Count > 0)
            {
                lines.Add("");
                lines.Add(Loc.T("uninstallLeftovers"));
                lines.AddRange(job.Leftovers.Take(shown).Select(l => "• " + l));
                if (job.Leftovers.Count > shown) lines.Add(Loc.F("uninstallMore", job.Leftovers.Count - shown));
            }
        }
        else
        {
            var programs = jobs.Count(j => !j.IsTrash);
            lines.Add(programs == jobs.Count ? Loc.F("uninstallAskMany", jobs.Count) : Loc.F("uninstallAskMixed", jobs.Count));
            lines.Add("");
            lines.AddRange(jobs.Take(shown * 2).Select(j => "• " + (j.IsTrash
                ? Loc.F("uninstallLineTrash", j.Name)
                : Loc.F("uninstallLineApp", j.Leftovers.Count == 0 ? j.Name : $"{j.Name} ({Loc.F("uninstallLeftoverCount", j.Leftovers.Count)})"))));
            if (jobs.Count > shown * 2) lines.Add(Loc.F("uninstallMore", jobs.Count - shown * 2));
        }
        if (jobs.Any(j => j.IsTrash && Directory.Exists(j.Trash)))
        {
            lines.Add("");
            lines.Add(Loc.T("uninstallTooBig"));
        }
        return MessageBox.Show(this, string.Join('\n', lines), "WinDock", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;
    }

    void StartDrag()
    {
        dragging = true;
        dragOut = false;
        dragHint = null;
        overBin = null;
        hover.Stop();
        preview?.Hide();
        HideName();
        hovered = pressedElement;
        pressedElement!.Opacity = 0.9;
        Panel.SetZIndex(Container(pressedElement), 10);
        pressedElement.CaptureMouse();
        pressedElement.LostMouseCapture += OnDragLost;
        panel?.BeginAnimation(LensPanel.AmplitudeProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(120)));
    }

    void OnDragLost(object sender, MouseEventArgs e)
    {
        if (dragging) EndDrag(null);
    }

    void EndDrag(Point? at)
    {
        var tile = pressed!;
        var element = pressedElement!;
        var bin = overBin;
        overBin = null;
        dragHint = null;
        dragging = false;
        pressed = null;
        element.LostMouseCapture -= OnDragLost;
        element.ReleaseMouseCapture();
        var shift = Shift(element);
        shift.X = 0;
        shift.Y = 0;
        element.Opacity = 1;
        Panel.SetZIndex(Container(element), 0);
        HideName();
        if (panel is { IsMouseOver: true }) panel.BeginAnimation(LensPanel.AmplitudeProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(140)));
        if (at is not { } point) return;
        if (tile is WidgetTile widget)
        {
            var siblings = vm.Tiles.OfType<WidgetTile>().Where(t => t != widget);
            vm.PlaceWidget(widget, siblings.FirstOrDefault(t => Strip.ItemContainerGenerator.ContainerFromItem(t) is FrameworkElement box
                                                              && Past(box, point)));
            return;
        }
        if (tile is AppTile app)
        {
            if (bin is not null)
            {
                Uninstall(bin, [Request(app)]);
                return;
            }
            if (dragOut)
            {
                Unpinned(app);
                return;
            }
            if (!app.IsPinned) return;
        }
        var pins = vm.Tiles.Where(t => t is AppTile { IsPinned: true } or GroupTile).ToList();
        var others = pins.Where(t => t != tile).ToList();
        var before = others.FirstOrDefault(t => Strip.ItemContainerGenerator.ContainerFromItem(t) is FrameworkElement box
                                                && Past(box, point));
        var index = pins.IndexOf(tile);
        var currentNext = index + 1 < pins.Count ? pins[index + 1] : null;
        if (before != currentNext) vm.Move(tile, before);
    }

    bool Past(FrameworkElement box, Point point) =>
        DockGeometry.Along(Edge, box.TranslatePoint(new Point(box.ActualWidth / 2, box.ActualHeight / 2), Root)) > DockGeometry.Along(Edge, point);

    UIElement Container(FrameworkElement element) => Strip.ItemContainerGenerator.ContainerFromItem(element.DataContext) as UIElement ?? element;

    void Unpinned(AppTile app)
    {
        if (vm.Unpin(app, vm.IsAlwaysPinned(app)) is { } back) ShowToast(Loc.F("unpinned", app.Name), back);
    }

    void OnArranged(int count, Action back)
    {
        if (panel is not null && IsVisible) ShowToast(Loc.F("placeMoved", count), back);
    }

    void ShowToast(string text, Action back)
    {
        undo = back;
        ToastText.Text = text;
        UndoText.Text = Loc.T("undo");
        Toast.Visibility = Visibility.Visible;
        PlaceBeside(Toast, ContentLine(), 10);
        Toast.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(150)));
        toastTimer.Stop();
        toastTimer.Start();
    }

    void HideToast()
    {
        toastTimer.Stop();
        undo = null;
        Toast.Visibility = Visibility.Collapsed;
    }

    void OnUndo(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        var back = undo;
        HideToast();
        back?.Invoke();
    }

    void OnPanelEnter(object sender, MouseEventArgs e)
    {
        if (panel is null) return;
        panel.Pointer = DockGeometry.Along(Edge, e.GetPosition(panel));
        panel.BeginAnimation(LensPanel.AmplitudeProperty,
            new DoubleAnimation(1, TimeSpan.FromMilliseconds(140)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
    }

    void OnPanelLeave(object sender, MouseEventArgs e)
    {
        panel?.BeginAnimation(LensPanel.AmplitudeProperty,
            new DoubleAnimation(0, TimeSpan.FromMilliseconds(220)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut } });
        HideName();
    }

    void OnPanelWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.Handled) return;
        e.Handled = true;
        if (DateTime.Now - lastWheel < TimeSpan.FromMilliseconds(220)) return;
        lastWheel = DateTime.Now;
        _ = vm.SwitchByAsync(e.Delta > 0 ? -1 : 1);
    }

    void OnTileWheel(object sender, MouseWheelEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not WidgetTile w || !w.Wheel(e.Delta > 0 ? 1 : -1)) return;
        e.Handled = true;
        w.Poke();
    }

    void OnTileLoaded(object sender, RoutedEventArgs e)
    {
        var element = (FrameworkElement)sender;
        var now = DateTime.Now;
        if (now - revealBurst > TimeSpan.FromMilliseconds(500))
        {
            revealBurst = now;
            revealOrder = 0;
        }
        var delay = TimeSpan.FromMilliseconds(Math.Min(revealOrder++, 14) * 26);
        var shift = Shift(element);
        element.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)) { BeginTime = delay, FillBehavior = FillBehavior.Stop });
        var rise = Vertical ? -14 * DockGeometry.Inward(Edge) : 14;
        shift.BeginAnimation(Vertical ? TranslateTransform.XProperty : TranslateTransform.YProperty, new DoubleAnimation(rise, 0, TimeSpan.FromMilliseconds(380))
        {
            BeginTime = delay,
            FillBehavior = FillBehavior.Stop,
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        });
    }

    public static TranslateTransform Shift(UIElement element)
    {
        if (element.RenderTransform is TranslateTransform { IsFrozen: false } t) return t;
        var fresh = new TranslateTransform();
        element.RenderTransform = fresh;
        return fresh;
    }

    void OnTileEnter(object sender, MouseEventArgs e)
    {
        var element = (FrameworkElement)sender;
        hovered = element;
        var name = Caption(element.DataContext);
        if (preview is { IsVisible: true } p)
        {
            if (element.DataContext is AppTile { IsRunning: true, IsFolder: false } app)
            {
                closePreview.Stop();
                if (p.Tile != app) ShowPreview(app, element);
                return;
            }
            closePreview.Start();
        }
        if (name is null) HideName();
        else ShowName(name);
        if (element.DataContext is AppTile { IsRunning: true, IsFolder: false }) hover.Start();
    }

    void OnTileLeave(object sender, MouseEventArgs e)
    {
        var element = (FrameworkElement)sender;
        element.Opacity = 1;
        if (hovered != element) return;
        hovered = null;
        hover.Stop();
        HideName();
        if (preview is { IsVisible: true }) closePreview.Start();
    }

    void ShowName(string text)
    {
        NameText.Text = text;
        NameTag.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(120)));
        PlaceName();
    }

    void HideName() => NameTag.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(90)));

    void PlaceName()
    {
        if (hovered is null || !hovered.IsLoaded || PresentationSource.FromVisual(hovered) is null) return;
        var bounds = hovered.TransformToAncestor(Root).TransformBounds(new Rect(hovered.RenderSize));
        PlaceBeside(NameTag, bounds, 8);
    }

    void OnTileDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        var element = (FrameworkElement)sender;
        element.Opacity = 0.72;
        pressedElement = element;
        pressed = element.DataContext switch { AppTile app when app.IsPinned || !app.IsFolder => app, GroupTile group => group, WidgetTile widget => widget, _ => null };
        pressAt = e.GetPosition(Root);
    }

    void OnTileUp(object sender, MouseButtonEventArgs e)
    {
        var element = (FrameworkElement)sender;
        e.Handled = true;
        if (dragging)
        {
            EndDrag(e.GetPosition(Root));
            return;
        }
        pressed = null;
        element.Opacity = 1;
        Press(element, e.ChangedButton);
    }

    void Press(FrameworkElement element, MouseButton button)
    {
        switch (element.DataContext)
        {
            case AppTile app:
                OnApp(app, element, button);
                break;
            case GroupTile group:
                if (button == MouseButton.Left) OpenGroup(group, element);
                else if (button == MouseButton.Right) GroupMenu(group);
                break;
            case StartTile:
                if (button == MouseButton.Left) ShellGuard.Start();
                else if (button == MouseButton.Right) ShellGuard.PowerMenu();
                break;
            case HintTile:
                if (button == MouseButton.Left) openSettings();
                break;
            case SystemTile when button == MouseButton.Left:
                OpenTray(element);
                break;
            case WidgetTile widget:
                if (button == MouseButton.Left && widget is ColorPickWidget picker) ColorPickWindow.Open(picker.Pick);
                else if (button == MouseButton.Left && widget is TextGrabWidget grab) TextGrabWindow.Open(area => _ = grab.Capture(area), grab.Fail);
                else if (button == MouseButton.Left && widget is SearchWidget) QuickSearchPanel.Open(vm.Main);
                else if (button == MouseButton.Left && widget.HasPanel) OpenPanel(widget, element);
                else if (button == MouseButton.Left)
                {
                    widget.Click(DateTime.Now);
                    widget.Poke();
                }
                else if (button == MouseButton.Right) WidgetMenu(widget, element);
                break;
        }
    }

    static string? Caption(object? item) => item switch
    {
        AppTile app => app.Name,
        GroupTile group => group.Name,
        StartTile s => s.Tip,
        HintTile h => h.Tip,
        _ => null
    };

    void OnApp(AppTile app, FrameworkElement element, MouseButton button)
    {
        var shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        var ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        if (button == MouseButton.Right)
        {
            AppMenu(app, element);
            return;
        }
        if (button == MouseButton.Left && ctrl && shift && app.ElevatedStart() is { } elevated)
        {
            RunElevated(elevated, app, element);
            return;
        }
        if (button == MouseButton.Middle || (button == MouseButton.Left && shift && !app.IsFolder))
        {
            Launch(app, element);
            return;
        }
        if (button != MouseButton.Left) return;
        if (ctrl)
        {
            if (app.RevealPath is { } path) Launcher.Reveal(path);
            return;
        }
        if (app.IsFolder)
        {
            OpenStack(app, element);
            return;
        }

        hover.Stop();
        var windows = app.Windows;
        if (windows.Count == 0)
        {
            Launch(app, element);
            return;
        }
        var foreground = Native.GetAncestor(keyboard ? returnTo : Native.GetForegroundWindow(), Native.GA_ROOTOWNER);
        if (windows.Count == 1)
        {
            var w = windows[0];
            if (w.Handle == foreground && !Native.IsIconic(w.Handle))
            {
                if (keyboard) Native.SetForegroundWindow(w.Handle);
                WindowTracker.Minimize(w.Handle);
            }
            else WindowTracker.Activate(w.Handle);
            preview?.Hide();
            return;
        }
        if (keyboard && KeyNav.NextWindow(windows.Select(w => w.Handle), foreground) is var next and not 0) WindowTracker.Activate(next);
        else if (windows.Any(w => w.Handle == foreground)) ShowPreview(app, element);
        else
        {
            WindowTracker.Activate(windows[0].Handle);
            preview?.Hide();
        }
    }

    void Launch(AppTile app, FrameworkElement element)
    {
        if (!app.Launch())
        {
            vm.Main.Notify(Loc.F("launchFailed", app.Name));
            return;
        }
        Bounce(element);
    }

    void RunElevated(System.Diagnostics.ProcessStartInfo info, AppTile app, FrameworkElement element)
    {
        switch (Launcher.Elevate(info))
        {
            case true: Bounce(element); break;
            case false: vm.Main.Notify(Loc.F("launchFailed", app.Name)); break;
        }
    }

    void Bounce(FrameworkElement element)
    {
        var bounce = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(760), FillBehavior = FillBehavior.Stop };
        var up = new QuadraticEase { EasingMode = EasingMode.EaseOut };
        var down = new QuadraticEase { EasingMode = EasingMode.EaseIn };
        var lift = IconSize * 0.32 * DockGeometry.Inward(Edge);
        bounce.KeyFrames.Add(new EasingDoubleKeyFrame(lift, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(170)), up));
        bounce.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(340)), down));
        bounce.KeyFrames.Add(new EasingDoubleKeyFrame(lift * 0.45, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(480)), up));
        bounce.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(620)), down));
        Shift(element).BeginAnimation(Vertical ? TranslateTransform.XProperty : TranslateTransform.YProperty, bounce);
    }

    void ShowPreview(AppTile app, FrameworkElement element)
    {
        if (!app.IsRunning) return;
        HideName();
        closePreview.Stop();
        if (preview is null)
        {
            preview = new PreviewWindow();
            preview.PointerEntered += () => closePreview.Stop();
            preview.PointerLeft += () => closePreview.Start();
            preview.Picked += h =>
            {
                WindowTracker.Activate(h);
                preview.Hide();
            };
        }
        var topLeft = element.PointToScreen(new Point(0, 0));
        var bottomRight = element.PointToScreen(new Point(element.ActualWidth, element.ActualHeight));
        var edge = DockGeometry.PreviewEdge(Edge, ScreenEdge(), DockGeometry.Across(Edge, topLeft), DockGeometry.Across(Edge, bottomRight));
        preview.ShowFor(app, Middle(topLeft, bottomRight), edge, TargetScreen(), Dark, Edge);
    }

    DockTheme Theme => DockTheme.Find(vm.Options.Theme, vm.Options.Custom);

    bool Dark => Theme.Dark;

    void OpenStack(AppTile app, FrameworkElement element)
    {
        if (app.Folder is not { } folder) return;
        ShowFlyout(new StackWindow(folder, Dark), element);
        folder.MarkSeen();
    }

    void OpenPanel(WidgetTile widget, FrameworkElement element)
    {
        Flyout? next = widget switch
        {
            ClaudeWidget => new ClaudePanel(ClaudeUsage.Shared, Dark),
            MusicWidget music => new MusicPanel(music, Dark),
            WeatherWidget weather => new WeatherPanel(weather.Service, Dark),
            NoteWidget note => new NotePanel(note, Dark),
            TodoWidget todo => new TodoPanel(todo, Dark),
            SnippetsWidget snippets => new SnippetsPanel(snippets, Dark),
            TextGrabWidget grab => new TextGrabPanel(grab, Dark),
            ClipboardWidget clipboard => new ClipboardPanel(clipboard, Dark),
            UnitsWidget units => new UnitsPanel(units, Dark),
            CalcWidget calc => new CalcPanel(calc, Dark),
            DrawWidget draw => new DrawPanel(draw, Dark),
            CounterWidget counter => new CounterPanel(counter, Dark),
            ScoreWidget score => new ScorePanel(score, Dark),
            UptimeWidget uptime => new UptimePanel(uptime, Dark),
            FeedWidget feed => new FeedPanel(feed, Dark),
            GitHubWidget github => new GitHubPanel(github, Dark),
            IntervalWidget interval => new IntervalPanel(interval, Dark),
            PasswordWidget password => new PasswordPanel(password, Dark),
            QrWidget qr => new QrPanel(qr, Dark),
            DiskWidget disk => new DiskPanel(disk, Dark),
            ServersWidget servers => new ServersPanel(servers, Dark),
            ShotsWidget shots => new ShotsPanel(shots, Screenshots.Folder(), Dark),
            PhotosWidget photos => new PhotosPanel(photos, Dark),
            UsageWidget => new UsagePanel(UsageMeter.Shared, Dark),
            ReminderWidget reminder => new ReminderPanel(reminder, Dark),
            HabitWidget habits => new HabitPanel(habits, Dark),
            CalendarWidget calendar => new CalendarPanel(calendar, Dark, DateOnly.FromDateTime(DateTime.Now)),
            RigdeckWidget rigdeck => Rigdeck(rigdeck, element),
            GamesWidget games => new GamesPanel(games, Dark),
            UninstallWidget uninstall => new UninstallPanel(uninstall, Dark),
            ConvertWidget convert => new ConvertPanel(convert, Dark),
            ShelfWidget shelf => new ShelfPanel(shelf, Dark, vm.Main.Notify),
            CleanupWidget cleanup => new CleanupPanel(cleanup, Dark),
            PowerWidget power => new PowerPanel(power, Dark),
            Cs2Widget => new Cs2Panel(Dark),
            _ => null
        };
        if (next is not null) ShowFlyout(next, element);
    }

    RigdeckPanel Rigdeck(RigdeckWidget widget, FrameworkElement element)
    {
        var rigdeck = new RigdeckPanel(widget, () =>
        {
            vm.Tracker.Refresh();
            return vm.Tracker.Windows;
        });
        rigdeck.Browse += path => ShowFlyout(new StackWindow(path, Dark), element);
        return rigdeck;
    }

    void OnMediaToggle(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (e.ChangedButton == MouseButton.Left) _ = MediaSessions.Shared.Toggle();
    }

    void OnMediaPrevious(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (e.ChangedButton == MouseButton.Left) _ = MediaSessions.Shared.Previous();
    }

    void OnMediaNext(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (e.ChangedButton == MouseButton.Left) _ = MediaSessions.Shared.Next();
    }

    void ShowFlyout(Flyout next, FrameworkElement element)
    {
        var key = (element.DataContext ?? element, next.GetType());
        if ((flyout is not null && flyoutKey == key) || (closedKey == key && DateTime.Now - closedAt < TimeSpan.FromMilliseconds(400)))
        {
            closedKey = null;
            flyout?.Close();
            next.Close();
            return;
        }
        HideName();
        preview?.Hide();
        flyout?.Close();
        flyout = next;
        flyoutKey = key;
        next.Closed += (_, _) =>
        {
            if (flyout != next) return;
            flyout = null;
            closedKey = key;
            closedAt = DateTime.Now;
        };
        var topLeft = element.PointToScreen(new Point(0, 0));
        var bottomRight = element.PointToScreen(new Point(element.ActualWidth, element.ActualHeight));
        next.ShowAt(Middle(topLeft, bottomRight), ScreenEdge(), TargetScreen(), Edge);
    }

    double Middle(Point topLeft, Point bottomRight) => (DockGeometry.Along(Edge, topLeft) + DockGeometry.Along(Edge, bottomRight)) / 2;

    public bool OpenNth(int n, bool fresh)
    {
        if (DockViewModel.NthApp(vm.Tiles, n) is not { } app) return false;
        var element = ElementOf(DockViewModel.Holder(vm.Tiles, app)) ?? Root;
        Dispatcher.BeginInvoke(() => OnApp(app, element, fresh ? MouseButton.Middle : MouseButton.Left));
        return true;
    }

    public void EnterKeyboard()
    {
        if (keyboard)
        {
            Leave(restore: true);
            return;
        }
        var first = KeyNav.Step(Names(), -1, 1);
        if (panel is null || !IsVisible || first < 0) return;
        returnTo = Native.GetForegroundWindow();
        keyboard = true;
        if (concealed) Reveal();
        preview?.Hide();
        SetNoActivate(false);
        Activate();
        Highlight(vm.Tiles[first]);
    }

    void Leave(bool restore)
    {
        if (!keyboard) return;
        keyboard = false;
        keyTile = null;
        FocusRing.Visibility = Visibility.Collapsed;
        Keyboard.ClearFocus();
        HideName();
        preview?.Hide();
        SetNoActivate(true);
        if (restore && returnTo != 0) Native.SetForegroundWindow(returnTo);
        returnTo = 0;
    }

    void OnKeyboardKey(object sender, KeyEventArgs e)
    {
        var mods = Keyboard.Modifiers;
        if (!keyboard || menuOpen || mods.HasFlag(ModifierKeys.Alt)) return;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var names = Names();
        var at = Position();
        switch (key)
        {
            case Key.Left:
            case Key.Up when Vertical:
                Go(KeyNav.Step(names, at, -1));
                break;
            case Key.Right:
            case Key.Down when Vertical:
                Go(KeyNav.Step(names, at, 1));
                break;
            case Key.Home: Go(KeyNav.Step(names, -1, 1)); break;
            case Key.End: Go(KeyNav.Step(names, -1, -1)); break;
            case Key.Enter:
            case Key.Space:
                Choose(MouseButton.Left);
                break;
            case Key.Apps:
            case Key.F10 when mods.HasFlag(ModifierKeys.Shift):
                Choose(MouseButton.Right);
                break;
            case Key.Escape:
                Leave(restore: true);
                break;
            default:
                if (key < Key.A || key > Key.Z || mods.HasFlag(ModifierKeys.Control)) return;
                Go(KeyNav.Letter(names, at, (char)('a' + (key - Key.A))));
                break;
        }
        e.Handled = true;
    }

    void Choose(MouseButton button)
    {
        if (keyTile is null || ElementOf(keyTile) is not { } element) return;
        if (button == MouseButton.Right) menuAnchor = element;
        Press(element, button);
        menuAnchor = null;
    }

    void Resume()
    {
        if (!keyboard) return;
        if (!IsActive) Leave(restore: false);
        else Go(Position() is >= 0 and var at ? at : KeyNav.Step(Names(), -1, 1));
    }

    void Go(int index)
    {
        if (index >= 0) Highlight(vm.Tiles[index]);
    }

    void Highlight(DockTile tile)
    {
        keyTile = tile;
        hovered = ElementOf(tile) ?? hovered;
        preview?.Hide();
        FocusRing.Visibility = Visibility.Visible;
        AutomationProperties.SetName(FocusRing, tile.Spoken);
        var alreadyFocused = FocusRing.IsKeyboardFocused;
        FocusRing.Focus();
        if (alreadyFocused) UIElementAutomationPeer.CreatePeerForElement(FocusRing)?.RaiseAutomationEvent(AutomationEvents.AutomationFocusChanged);
        PlaceRing();
        ShowName(KeyboardLabel(tile));
    }

    static string KeyboardLabel(DockTile tile) => tile switch
    {
        WidgetTile widget => Loc.T("widget_" + widget.Kind),
        SystemTile => Loc.T("systemArea"),
        _ => Caption(tile) ?? tile.Spoken
    };

    void PlaceRing()
    {
        if (!keyboard || keyTile is null || ElementOf(keyTile) is not { IsLoaded: true } element) return;
        var bounds = element.TransformToAncestor(Root).TransformBounds(new Rect(element.RenderSize));
        FocusRing.Width = bounds.Width + 6;
        FocusRing.Height = bounds.Height + 6;
        Canvas.SetLeft(FocusRing, bounds.Left - 3);
        Canvas.SetTop(FocusRing, bounds.Top - 3);
    }

    public static FrameworkElement? ElementIn(ItemsControl strip, object item) =>
        strip.ItemContainerGenerator.ContainerFromItem(item) is ContentPresenter { } presenter && VisualTreeHelper.GetChildrenCount(presenter) > 0
            ? VisualTreeHelper.GetChild(presenter, 0) as FrameworkElement
            : null;

    FrameworkElement? ElementOf(DockTile tile) => ElementIn(Strip, tile);

    IReadOnlyList<string?> Names() => vm.Tiles.Select(t => t is SeparatorTile ? null : t.Spoken).ToList();

    int Position() => keyTile is null ? -1 : vm.Tiles.IndexOf(keyTile);

    void SetNoActivate(bool on)
    {
        var ex = (long)Native.GetWindowLongPtr(hwnd, Native.GWL_EXSTYLE);
        Native.SetWindowLongPtr(hwnd, Native.GWL_EXSTYLE, (nint)(on ? ex | Native.WS_EX_NOACTIVATE : ex & ~Native.WS_EX_NOACTIVATE));
    }

    void OnTrayClick(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        OpenTray((FrameworkElement)sender);
    }

    void OpenTray(FrameworkElement element)
    {
        if (vm.Shell.Peeking) PeekTaskbar();
        else ShowFlyout(new TrayPanel(Dark, PeekTaskbar), element);
    }

    void PeekTaskbar()
    {
        var show = !vm.Shell.Peeking;
        vm.Shell.Peek(show);
        if (show) poll.Start();
        peekAway = 0;
        if (show && Native.FindWindow("Shell_TrayWnd", null) is var bar && bar != 0) Native.SetForegroundWindow(bar);
    }

    void OnStatusClick(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        var bounds = TargetScreen().Bounds;
        var monitor = Native.MonitorFromPoint(new Native.Point { X = bounds.Left + bounds.Width / 2, Y = bounds.Top + bounds.Height / 2 }, 2);
        ShowFlyout(new QuickPanel(Dark, monitor), (FrameworkElement)sender);
    }

    void OnVolumeClick(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (e.ChangedButton == MouseButton.Middle)
        {
            if (Audio.Read() is { } now) Audio.SetMute(!now.Muted);
            vm.System.RefreshVolume();
            return;
        }
        if (e.ChangedButton != MouseButton.Left) return;
        var clickedAt = DateTime.Now;
        if (clickedAt - lastVolumeClick < TimeSpan.FromMilliseconds(Native.GetDoubleClickTime()))
        {
            lastVolumeClick = DateTime.MinValue;
            flyout?.Close();
            closedKey = null;
            Audio.SwapOutput(vm.Main.Settings.FavoriteOutputs);
            vm.System.RefreshVolume();
            return;
        }
        lastVolumeClick = clickedAt;
        ShowFlyout(new SoundPanel(Dark, vm.Main.Settings), (FrameworkElement)sender);
    }

    void OnVolumeWheel(object sender, MouseWheelEventArgs e)
    {
        e.Handled = true;
        Audio.Nudge(e.Delta > 0 ? 1 : -1);
        vm.System.RefreshVolume();
    }

    void OnMicClick(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        Audio.ToggleMic();
        vm.System.RefreshVolume();
        vm.RefreshMic();
    }

    void OnClockClick(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        ShellGuard.Notifications();
    }

    void OnDesktopClick(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        ShellGuard.ShowDesktop();
    }

    void OnSwitched()
    {
        vm.Opener.Cancel();
        ApplyAccent(true);
        flyout?.Close();
        preview?.Hide();
        if (vm.Active is not { } env || panel is null) return;
        BannerText.Text = $"{env.Glyph}  {env.Name}";
        Banner.Background = accent;
        PlaceBeside(Banner, ContentLine(), 14);
        var show = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(1700) };
        show.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(160))));
        show.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1250))));
        show.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1700))));
        Banner.BeginAnimation(OpacityProperty, show);
        if (vm.Options.AutoHide)
        {
            Reveal();
            away = -18;
        }
    }

    public static bool Polls(bool autoHide, bool peeking, bool fullscreen) => peeking || autoHide && !fullscreen;

    void Poll()
    {
        if (!Polls(vm.Options.AutoHide, vm.Shell.Peeking, fullscreen))
        {
            poll.Stop();
            return;
        }
        if (!IsVisible && !fullscreen) return;
        Native.GetCursorPos(out var p);
        var screen = TargetScreen().Bounds;

        if (vm.Shell.Peeking)
        {
            var bar = Native.FindWindow("Shell_TrayWnd", null);
            var over = Native.GetWindowRect(bar, out var r) && p.X >= r.Left && p.X < r.Right && p.Y >= r.Top - 4 && p.Y <= r.Bottom;
            peekAway = over ? 0 : peekAway + 1;
            if (peekAway > 30 && !Native.GetForegroundWindow().Equals(bar)) vm.Shell.Peek(false);
        }

        if (!vm.Options.AutoHide || fullscreen) return;
        var shared = DockGeometry.Shared(Edge, screen, Forms.Screen.AllScreens.Select(s => s.Bounds));
        var edge = DockGeometry.AtEdge(Edge, screen, p.X, p.Y, shared);
        if (concealed)
        {
            if (edge) Reveal();
            return;
        }
        var busy = keyboard || menuOpen || dragging || undo is not null || (panel?.IsMouseOver ?? false) || preview is { IsVisible: true } || flyout is not null;
        away = busy || edge ? Math.Min(away, 0) : away + 1;
        if (away > 7) Conceal();
    }

    void Conceal()
    {
        concealed = true;
        vm.SetOffScreen(this, true);
        preview?.Hide();
        var distance = DockGeometry.Hidden(Edge, BarHeight, EdgeGap);
        SlideTo(distance, 220, EasingMode.EaseIn);
    }

    void Reveal()
    {
        concealed = false;
        vm.SetOffScreen(this, fullscreen);
        away = 0;
        SlideTo(new Vector(), 200, EasingMode.EaseOut);
    }

    void SlideTo(Vector to, int milliseconds, EasingMode mode)
    {
        var time = TimeSpan.FromMilliseconds(milliseconds);
        var ease = new CubicEase { EasingMode = mode };
        Slide.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(to.X, time) { EasingFunction = ease });
        Slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(to.Y, time) { EasingFunction = ease });
    }

    void CheckFullscreen()
    {
        var top = Native.GetForegroundWindow();
        if (!MonitorOf(top, out _)) top = vm.Tracker.Windows.FirstOrDefault(w => !w.Minimized && MonitorOf(w.Handle, out _))?.Handle ?? 0;
        var now = IsFullscreen(top);
        if (now == fullscreen) return;
        fullscreen = now;
        vm.SetOffScreen(this, fullscreen || concealed);
        if (!vm.Options.Enabled) return;
        if (fullscreen)
        {
            preview?.Hide();
            Hide();
        }
        else
        {
            Show();
            ApplyOptions();
        }
    }

    bool IsFullscreen(nint window)
    {
        if (window == 0 || hwnd == 0) return false;
        if (Native.ClassOf(window) is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd") return false;
        Native.GetWindowThreadProcessId(window, out var pid);
        if (pid == Environment.ProcessId) return false;
        if (!MonitorOf(window, out var m) || !Native.GetWindowRect(window, out var r)) return false;
        if (r.Left > m.Left || r.Top > m.Top || r.Right < m.Right || r.Bottom < m.Bottom) return false;
        return !Native.IsZoomed(window) || (r.Left == m.Left && r.Top == m.Top && r.Right == m.Right && r.Bottom == m.Bottom);
    }

    bool MonitorOf(nint window, out Native.Rect m)
    {
        m = default;
        if (window == 0) return false;
        var info = new Native.MonitorInfo { Size = Marshal.SizeOf<Native.MonitorInfo>() };
        if (!Native.GetMonitorInfo(Native.MonitorFromWindow(window, 2), ref info)) return false;
        m = info.Monitor;
        var screen = TargetScreen().Bounds;
        return m.Left == screen.Left && m.Top == screen.Top;
    }

    void OnPanelMenu(object sender, MouseButtonEventArgs e)
    {
        if (e.Handled) return;
        e.Handled = true;
        var menu = new ContextMenu();
        foreach (var p in vm.Main.Presets)
        {
            var preset = p;
            menu.Items.Add(Item($"{p.Glyph}  {p.Name}", () => vm.Pick(preset), p == vm.Active));
        }
        var openable = EnvironmentOpener.Pending(vm.Tiles, vm.IsAlwaysPinned).Count;
        if (openable > 0) menu.Items.Add(Item(openable > 8 ? Loc.F("openEnvironmentCount", openable) : Loc.T("openEnvironment"), OpenEnvironment));
        if (vm.Active is { } active)
        {
            menu.Items.Add(Item(Loc.T("placeSave"), () => vm.Main.SavePlaces(active)));
            if (active.HasPlaces) menu.Items.Add(Item(Loc.T("placeNow"), () => vm.Main.ArrangeWindows(active)));
        }
        if (menu.Items.Count > 0) menu.Items.Add(new Separator());
        menu.Items.Add(Item(Loc.T("replaceTaskbar"), () => vm.Options.ReplaceTaskbar = !vm.Options.ReplaceTaskbar, vm.Options.ReplaceTaskbar));
        menu.Items.Add(Item(Loc.T("autoHide"), () => vm.Options.AutoHide = !vm.Options.AutoHide, vm.Options.AutoHide));
        menu.Items.Add(Item(Loc.T("followWindows"), () => vm.Options.FollowWindows = !vm.Options.FollowWindows, vm.Options.FollowWindows));
        menu.Items.Add(Item(Loc.T("trayStartup"), () => vm.Options.StartWithWindows = !vm.Options.StartWithWindows, vm.Options.StartWithWindows));
        menu.Items.Add(Item(Loc.T("compactWidgets"), () => vm.Options.CompactWidgets = !vm.Options.CompactWidgets, vm.Options.CompactWidgets));
        if (global::System.Windows.Forms.Screen.AllScreens.Length > 1)
            menu.Items.Add(Item(Loc.T("perScreen"), () => vm.Options.PerScreen = !vm.Options.PerScreen, vm.Options.PerScreen));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item(Loc.T("dockSettings"), openSettings));
        menu.Items.Add(Item(Loc.T("trayExit"), () => Application.Current.Shutdown()));
        Open(menu);
    }

    async void OpenEnvironment()
    {
        vm.ForgetArranged();
        var failed = await vm.Opener.Run(EnvironmentOpener.Pending(vm.Tiles, vm.IsAlwaysPinned), app =>
        {
            vm.ExpectWindows(app);
            return app.Launch();
        }, ct => Task.Delay(400, ct));
        if (EnvironmentOpener.Warning(failed) is { } warning) vm.Main.Notify(warning);
    }

    void OnSeparatorMenu(object sender, MouseButtonEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not SeparatorTile { Pin: { } separator }) return;
        e.Handled = true;
        HideName();
        var menu = new ContextMenu();
        menu.Items.Add(Item(Loc.T("removeSeparator"), () =>
        {
            if (vm.RemoveSeparator(separator) is { } back) ShowToast(Loc.T("separatorRemoved"), back);
        }));
        Open(menu);
    }

    void OpenGroup(GroupTile group, FrameworkElement element)
    {
        HideName();
        hover.Stop();
        preview?.Hide();
        ShowFlyout(new GroupWindow(group, Dark, (app, button) =>
        {
            if (button == MouseButton.Right) AppMenu(app, element, () => LeaveGroup(app));
            else OnApp(app, element, button);
        }), element);
    }

    void GroupMenu(GroupTile group)
    {
        HideName();
        var menu = new ContextMenu();
        menu.Items.Add(Item(Loc.T("groupUngroup"), () =>
        {
            if (vm.Ungroup(group) is { } back) ShowToast(Loc.T("groupUngrouped"), back);
        }));
        Open(menu);
    }

    void LeaveGroup(AppTile app)
    {
        if (vm.LeaveGroup(app) is { } back) ShowToast(Loc.F("groupLeft", app.Name), back);
    }

    void GroupWithNext(AppTile app)
    {
        if (vm.GroupWithNext(app) is { } back) ShowToast(Loc.T("grouped"), back);
    }

    void AppMenu(AppTile app, FrameworkElement element, Action? leave = null)
    {
        HideName();
        hover.Stop();
        preview?.Hide();
        var menu = new ContextMenu();
        if (app.IsFolder) menu.Items.Add(Item(Loc.T("openFolder"), () => Launcher.OpenFile(app.Folder!.Path)));
        else menu.Items.Add(Item(app.IsRunning ? Loc.T("newWindow") : Loc.T("open"), () => Launch(app, element)));
        if (app.ElevatedStart() is { } elevated) menu.Items.Add(Item(Loc.T("openAsAdmin"), () => RunElevated(elevated, app, element)));
        menu.Items.Add(new Separator());
        if (app.IsPinned)
        {
            var everywhere = vm.IsAlwaysPinned(app);
            menu.Items.Add(Item(Loc.T(everywhere ? "unpinEverywhere" : "unpinHere"), () => Unpinned(app)));
            menu.Items.Add(Item(Loc.T("separatorAfter"), () => vm.SeparatorAfter(app)));
            if (leave is null) menu.Items.Add(Item(Loc.T("groupWithNext"), () => GroupWithNext(app), enabled: vm.CanGroupWithNext(app)));
            else menu.Items.Add(Item(Loc.T("groupLeave"), leave));
        }
        else
        {
            menu.Items.Add(Item(Loc.T("pinHere"), () => vm.Pin(app, false), enabled: vm.Active is not null));
            menu.Items.Add(Item(Loc.T("pinEverywhere"), () => vm.Pin(app, true)));
        }
        if (app.RevealPath is { } path) menu.Items.Add(Item(Loc.T("showInExplorer"), () => Launcher.Reveal(path)));
        if (app.IsRunning)
        {
            menu.Items.Add(new Separator());
            var windows = app.Windows.ToList();
            var processIds = WindowTracker.ProcessIds(windows);
            if (processIds.Count > 0)
                menu.Items.Add(Item(Loc.T("endProcess"), () =>
                {
                    if (!TrayApps.End(processIds)) vm.Main.Notify($"{app.Name}: {Loc.T("trayEndFailed")}");
                }));
            menu.Items.Add(Item(windows.Count == 1 ? Loc.T("closeWindow") : Loc.F("closeWindows", windows.Count),
                () => windows.ForEach(w => WindowTracker.Close(w.Handle))));
        }
        Open(menu);
        if (app.Opener() is { } opener) AddRecentFiles(menu, opener.Exe);
    }

    async void AddRecentFiles(ContextMenu menu, string exe)
    {
        var files = await Task.Run(() => RecentFiles.ForApp(exe));
        if (files.Count == 0 || !menu.IsOpen) return;
        var recent = new MenuItem { Header = Loc.T("recentFiles") };
        foreach (var file in files)
        {
            var item = Item(Path.GetFileName(file).Replace("_", "__"), () => Launcher.OpenFile(file));
            item.ToolTip = file;
            recent.Items.Add(item);
        }
        var at = menu.Items.IndexOf(menu.Items.OfType<Separator>().First()) + 1;
        menu.Items.Insert(at, recent);
        menu.Items.Insert(at + 1, new Separator());
    }

    void WidgetMenu(WidgetTile widget, FrameworkElement element)
    {
        var menu = new ContextMenu();
        if (widget is ColorPickWidget picker && picker.Recent.Count > 0) menu.Items.Add(RecentColors(picker));
        if (widget is TextGrabWidget) menu.Items.Add(Item(Loc.T("textGrabRecent"), () => OpenPanel(widget, element)));
        if (widget is StopwatchWidget watch && watch.CanMark) menu.Items.Add(Item(Loc.T("stopwatchLap"), () =>
        {
            watch.Mark(DateTime.Now);
            widget.Poke();
        }));
        if (widget.CanReset) menu.Items.Add(Item(Loc.T("reset"), () =>
        {
            widget.Reset();
            widget.Poke();
        }));
        if (widget.Wide && !Vertical) AddSizes(menu, widget);
        if (WidgetSettings.Has(widget.Spec)) menu.Items.Add(Item(Loc.T("widgetSettings"), () => WidgetSettingsWindow.Open(widget)));
        if (menu.Items.Count > 0) menu.Items.Add(new Separator());
        menu.Items.Add(Item(Loc.T(Vertical ? "widgetUp" : "widgetLeft"), () => vm.MoveWidget(widget, -1), enabled: vm.Neighbor(widget, -1) is not null));
        menu.Items.Add(Item(Loc.T(Vertical ? "widgetDown" : "widgetRight"), () => vm.MoveWidget(widget, 1), enabled: vm.Neighbor(widget, 1) is not null));
        menu.Items.Add(new Separator());
        var looks = new MenuItem { Header = Loc.T("widgetLook") };
        foreach (var look in WidgetLooks.All)
            looks.Items.Add(Item(Loc.T("widgetLook_" + look), () => vm.Options.WidgetLook = look, vm.Options.WidgetLook == look));
        menu.Items.Add(looks);
        menu.Items.Add(Item(Loc.T("editWidgets"), openSettings));
        Open(menu);
    }

    static MenuItem RecentColors(ColorPickWidget picker)
    {
        var recent = new MenuItem { Header = Loc.T("colorPickRecentMenu") };
        foreach (var hex in picker.Recent)
        {
            var item = Item(hex, () => picker.Pick(hex));
            item.Icon = new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(3), BorderThickness = new Thickness(1), BorderBrush = Brush("#66FFFFFF"), Background = new SolidColorBrush(WidgetLooks.Hex(hex)) };
            recent.Items.Add(item);
        }
        return recent;
    }

    void AddSizes(ContextMenu menu, WidgetTile widget)
    {
        var square = widget.Square(vm.Options.CompactWidgets);
        menu.Items.Add(Item(Loc.T("widgetSquare"), () => Resize(widget, WidgetSpec.SquareSize), square));
        if (widget is not MusicWidget)
        {
            menu.Items.Add(Item(Loc.T("widgetWide"), () => Resize(widget, WidgetSpec.WideSize), !square));
            return;
        }
        var size = widget.Spec.Size;
        menu.Items.Add(Item(Loc.T("musicPause"), () => Resize(widget, WidgetSpec.WideSize),
            !square && size is not (WidgetSpec.FullSize or WidgetSpec.BackdropSize)));
        menu.Items.Add(Item(Loc.T("musicFull"), () => Resize(widget, WidgetSpec.FullSize), size == WidgetSpec.FullSize));
        menu.Items.Add(Item(Loc.T("musicBackdrop"), () => Resize(widget, WidgetSpec.BackdropSize), size == WidgetSpec.BackdropSize));
    }

    void Resize(WidgetTile widget, string size)
    {
        widget.Resize(size);
        vm.Options.Retemplate();
    }

    static MenuItem Item(string header, Action click, bool check = false, bool enabled = true)
    {
        var item = new MenuItem { Header = header, IsChecked = check, IsEnabled = enabled };
        item.Click += (_, _) => click();
        return item;
    }

    void Open(ContextMenu menu)
    {
        menuOpen = true;
        if (menuAnchor is { } anchor)
        {
            menu.PlacementTarget = anchor;
            menu.Placement = Edge switch
            {
                DockEdge.Top => PlacementMode.Bottom,
                DockEdge.Left => PlacementMode.Right,
                DockEdge.Right => PlacementMode.Left,
                _ => PlacementMode.Top
            };
        }
        else menu.Placement = PlacementMode.MousePoint;
        Native.SetForegroundWindow(hwnd);
        menu.Closed += (_, _) =>
        {
            menuOpen = false;
            menuClosedAt = DateTime.Now;
            if (keyboard) Dispatcher.BeginInvoke(Resume, DispatcherPriority.Background);
        };
        menu.IsOpen = true;
    }

    void OnDragOver(object sender, DragEventArgs e)
    {
        e.Handled = true;
        if (SiteDrop.FromDrop(e.Data) is not null)
        {
            Spring(null);
            HideName();
            hovered = null;
            e.Effects = vm.Active is null ? DragDropEffects.None : DragDropEffects.Link;
            return;
        }
        Spring(DropTarget(e, false)?.App);
        var files = e.Data.GetDataPresent(DataFormats.FileDrop);
        if (files && DropWidgetAt(e.GetPosition(Root)) is { } target && Strip.ItemContainerGenerator.ContainerFromItem(target) is FrameworkElement box)
        {
            e.Effects = target is ConvertWidget ? DragDropEffects.Copy : DragDropEffects.Link;
            if (hovered != box)
            {
                hovered = box;
                ShowName(Loc.T(target switch { ConvertWidget => "dropToConvert", ShelfWidget => "dropToShelf", _ => "dropToUninstall" }));
            }
            return;
        }
        if (files && DropTarget(e, true) is (var folder, var folderElement))
        {
            var sources = (string[])e.Data.GetData(DataFormats.FileDrop)!;
            var path = folder.Folder!.Path;
            var accepted = FolderDrop.Accepts(sources, path);
            var copy = Copies(sources, path, e);
            e.Effects = !accepted ? DragDropEffects.None : copy ? DragDropEffects.Copy : DragDropEffects.Move;
            var text = accepted ? Loc.F(copy ? "copyTo" : "moveTo", folder.Name) : null;
            var entered = hovered != folderElement;
            hovered = folderElement;
            if (text is null) HideName();
            else if (entered || NameText.Text != text) ShowName(text);
            return;
        }
        if (files && DropTarget(e, false) is (var app, var element))
        {
            var opens = app.Opener() is not null;
            e.Effects = opens ? DragDropEffects.Copy : DragDropEffects.None;
            if (hovered != element)
            {
                hovered = element;
                ShowName(Loc.F(opens ? "openWith" : "cantOpen", app.Name));
            }
            return;
        }
        if (hovered is not null && hovered.DataContext is AppTile or UninstallWidget or ConvertWidget or ShelfWidget) HideName();
        hovered = null;
        e.Effects = files && vm.Active is not null ? DragDropEffects.Link : DragDropEffects.None;
    }

    (AppTile App, FrameworkElement Element)? DropTarget(DragEventArgs e, bool folder)
    {
        (AppTile, FrameworkElement)? found = null;
        for (var d = e.OriginalSource as DependencyObject; d is Visual; d = VisualTreeHelper.GetParent(d))
        {
            if (d is not FrameworkElement { DataContext: AppTile app } element || app.IsFolder != folder) break;
            found = (app, element);
        }
        return found;
    }

    static bool Copies(string[] files, string folder, DragEventArgs e) =>
        !e.AllowedEffects.HasFlag(DragDropEffects.Move) ||
        files.Any(f => FolderDrop.Copies(f, folder, e.KeyStates.HasFlag(DragDropKeyStates.ControlKey), e.KeyStates.HasFlag(DragDropKeyStates.ShiftKey)));

    void OnDrop(object sender, DragEventArgs e)
    {
        Spring(null);
        if (SiteDrop.FromDrop(e.Data) is { } site)
        {
            HideName();
            hovered = null;
            if (vm.Active is { } active)
            {
                vm.Main.AddPrograms(active, [site]);
                SiteIcons.Request(site);
                e.Effects = DragDropEffects.Link;
            }
            return;
        }
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] files) return;
        HideName();
        hovered = null;
        switch (DropWidgetAt(e.GetPosition(Root)))
        {
            case UninstallWidget bin:
                Uninstall(bin, files.Select(f => new UninstallRequest(f, null, null, CanTrash: true)).ToList());
                return;
            case ConvertWidget converter:
                Convert(converter, files);
                return;
            case ShelfWidget shelf:
                shelf.Add(files);
                return;
        }
        if (DropTarget(e, true) is (var folder, _))
        {
            var path = folder.Folder!.Path;
            var accepted = FolderDrop.Accepts(files, path);
            e.Effects = accepted ? DragDropEffects.Copy : DragDropEffects.None;
            if (accepted) FolderDrop.Transfer(files, path, Copies(files, path, e));
            return;
        }
        if (DropTarget(e, false) is (var app, _))
        {
            if (app.Opener() is not (var exe, var args)) return;
            if (Launcher.OpenWith(exe, args, files))
            {
                if (ElementOf(app) is { } element) Bounce(element);
            }
            else vm.Main.Notify(Loc.F("launchFailed", app.Name));
            return;
        }
        if (vm.Active is not { } env) return;
        var items = files
            .Where(f => File.Exists(f) || Directory.Exists(f))
            .Select(f => new PinItem { Name = Directory.Exists(f) ? new DirectoryInfo(f).Name : Path.GetFileNameWithoutExtension(f), Target = f })
            .ToList();
        if (items.Count > 0) vm.Main.AddPrograms(env, items);
    }

    static SolidColorBrush Brush(string hex)
    {
        var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        b.Freeze();
        return b;
    }

    static LinearGradientBrush Gradient(string top, string bottom)
    {
        var b = new LinearGradientBrush((Color)ColorConverter.ConvertFromString(top), (Color)ColorConverter.ConvertFromString(bottom), 90);
        b.Freeze();
        return b;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        Reserve(false);
        poll.Stop();
        hover.Stop();
        closePreview.Stop();
        toastTimer.Stop();
        preview?.Close();
        flyout?.Close();
        vm.Layout -= OnLayout;
        vm.Switched -= OnSwitched;
        vm.Main.Arranged -= OnArranged;
        vm.Options.Changed -= OnOption;
        vm.Tracker.Changed -= CheckFullscreen;
        vm.Tracker.Reshaped -= CheckFullscreen;
        vm.Tracker.Flagged -= OnFlagged;
        nag.Stop();
        spring.Stop();
        Native.DeregisterShellHookWindow(hwnd);
        vm.ForgetWindow(this);
        SystemParameters.StaticPropertyChanged -= OnSystemParameter;
        base.OnClosing(e);
    }
}
