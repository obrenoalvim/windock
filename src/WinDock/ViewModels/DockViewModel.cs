using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using WinDock.Models;
using WinDock.Services;

namespace WinDock.ViewModels;

public sealed partial class DockViewModel : ObservableObject, IDisposable
{
    public const int IconPixels = 128;

    static readonly NoticeSound sound = new(() => SystemSounds.Exclamation.Play());

    readonly MainViewModel main;
    readonly ShellGuard shell;
    readonly WindowTracker tracker;
    readonly bool owner;
    readonly string? screen;
    readonly Dictionary<string, DockTile> cache = [];
    readonly Dictionary<string, WidgetTile> widgets = [];
    readonly DispatcherTimer tick = new();
    readonly HashSet<WidgetTile> lastShown = [];
    bool wakePending, listening, awaking, measuring;
    DateTime systemDue, ticked;
    readonly DispatcherTimer persist = new() { Interval = TimeSpan.FromMilliseconds(700) };
    readonly DispatcherTimer musicGrace = new() { Interval = TimeSpan.FromSeconds(3) };
    readonly HashSet<PresetViewModel> dirty = [];
    readonly StartTile start = new();
    readonly HintTile hint = new();
    readonly SystemTile system = new();
    List<AppMatch> always = [];
    string? activeId;
    string? onlyScreen;
    DateTime nextEnforce;
    bool offScreen;
    bool taskbarAutoHides = ShellGuard.TaskbarAutoHides();
    DateTime nextTaskbarCheck;

    public DockViewModel(MainViewModel main, ShellGuard shell, string? screen = null, WindowTracker? shared = null)
    {
        this.main = main;
        this.shell = shell;
        this.screen = screen;
        owner = shared is null;
        tracker = shared ?? new WindowTracker();
        onlyScreen = screen;
        activeId = Active?.Id;
        if (owner) tracker.ActiveEnvironment = activeId;
        tracker.Changed += Rebuild;
        tracker.Changed += OnArrivals;
        if (owner)
        {
            main.OpenWindows = () => tracker.OpenWindows;
            tracker.Changed += main.Evaluate;
        }
        tracker.Reshaped += OnReshaped;
        main.PropertyChanged += OnMain;
        main.PresetChanged += OnPreset;
        main.Flushing += Persist;
        main.Presets.CollectionChanged += OnPresets;
        main.Dock.Changed += OnOption;
        Loc.Instance.PropertyChanged += OnLanguage;
        tick.Tick += (_, _) => Tick();
        system.Woke += Wake;
        if (owner) tracker.TaskbarShown += OnTaskbarShown;
        persist.Tick += (_, _) => Persist();
        musicGrace.Tick += (_, _) =>
        {
            musicGrace.Stop();
            Rebuild();
        };
        MediaSessions.Shared.Changed += OnMedia;
        Cs2Gsi.Shared.Changed += OnCs2;
        Badges.Changed += Rebuild;
        SiteIcons.Saved += OnSiteIcon;
        Badges.Start();
        if (owner && !main.Dock.Enabled) Badges.Paused = true;
        Microsoft.Win32.SystemEvents.SessionSwitch += OnSession;
        Rebuild();
        Tick();
    }

    public ObservableCollection<DockTile> Tiles { get; } = [];
    public EnvironmentOpener Opener { get; } = new();
    static readonly TimeSpan EnterGrace = TimeSpan.FromSeconds(3), LaunchGrace = TimeSpan.FromMinutes(1);
    readonly ArrivalQueue arrivals = new();
    readonly List<MovedWindow> arranged = [];
    public MainViewModel Main => main;
    public DockOptions Options => main.Dock;
    public WindowTracker Tracker => tracker;
    public ShellGuard Shell => shell;
    public SystemTile System => system;
    public bool SystemVisible => Options.ReplaceTaskbar || taskbarAutoHides;

    public PresetViewModel? Active =>
        screen is not null && Options.ScreenEnvironments.TryGetValue(screen, out var id) && main.Presets.FirstOrDefault(p => p.Id == id) is { } own
            ? own
            : main.Active;

    public string? OnlyScreen
    {
        get => onlyScreen;
        set
        {
            if (onlyScreen == value) return;
            onlyScreen = value;
            Rebuild();
        }
    }

    readonly Dictionary<object, bool> windowsOff = [];

    public void SetOffScreen(object window, bool off)
    {
        windowsOff[window] = off;
        Recount();
    }

    public void ForgetWindow(object window)
    {
        if (windowsOff.Remove(window)) Recount();
    }

    void Recount()
    {
        var all = windowsOff.Count > 0 && windowsOff.Values.All(v => v);
        if (offScreen == all) return;
        offScreen = all;
        if (!all) Tick(all: true);
    }

    public bool Locked { get; private set; }

    public void SetLocked(bool locked)
    {
        if (Locked == locked) return;
        Locked = locked;
        PauseBadges();
        if (!locked) Tick(all: true);
    }

    void PauseBadges()
    {
        if (owner) Badges.Paused = Locked || !Options.Enabled;
    }

    void OnSession(object sender, Microsoft.Win32.SessionSwitchEventArgs e)
    {
        if (e.Reason is Microsoft.Win32.SessionSwitchReason.SessionLock or Microsoft.Win32.SessionSwitchReason.SessionUnlock)
            global::System.Windows.Application.Current?.Dispatcher.BeginInvoke(() => SetLocked(e.Reason == Microsoft.Win32.SessionSwitchReason.SessionLock));
    }

    public event Action? Switched;
    public event Action? Layout;

    void OnMain(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.Active)) OnActiveChanged();
    }

    void OnPreset(PresetViewModel p)
    {
        if (p == main.Always) always = [];
        if (p == Active || p == main.Always) Rebuild();
        else KeepMetering();
    }

    void KeepMetering()
    {
        var metering = main.Presets.Any(p => p.Model.ShownWidgets.Any(w => w.Kind == WidgetSpec.Usage));
        if (metering == measuring) return;
        measuring = metering;
        if (measuring) UsageMeter.Shared.Hold();
        else UsageMeter.Shared.Release();
    }

    void OnPresets(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e) => Rebuild();

    void OnLanguage(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => Tick(all: true);

    void Wake()
    {
        if (wakePending) return;
        wakePending = true;
        global::System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            wakePending = false;
            Tick();
        });
    }

    void OnTaskbarShown()
    {
        if (shell.TaskbarHidden) shell.Enforce();
    }

    void OnReshaped()
    {
        if (onlyScreen is not null) Rebuild();
    }

    void OnOption(string name)
    {
        if (name == nameof(DockOptions.Enabled)) PauseBadges();
        if (owner && name == nameof(DockOptions.FollowWindows) && !Options.FollowWindows)
        {
            tracker.ShowAll();
            shell.SetHiddenWindows([]);
        }
        if (name is nameof(DockOptions.ReplaceTaskbar) or nameof(DockOptions.IconStyle) or nameof(DockOptions.Theme)) Rebuild();
    }

    void OnActiveChanged()
    {
        if (owner && main.Active?.Id is var mainId && mainId != tracker.ActiveEnvironment)
        {
            if (Options.FollowWindows) tracker.SwitchEnvironment(tracker.ActiveEnvironment, mainId, w => IsShared(w) || OpensActive(w));
            else tracker.ActiveEnvironment = mainId;
            if (Options.FollowWindows) shell.SetHiddenWindows(tracker.HiddenHandles);
        }
        Followed();
    }

    void Followed()
    {
        var to = Active?.Id;
        if (to == activeId) return;
        activeId = to;
        OnPropertyChanged(nameof(Active));
        Rebuild();
        Switched?.Invoke();
        if (owner || to != main.Active?.Id) ArrangeOnEnter();
    }

    void ArrangeOnEnter()
    {
        ForgetArranged();
        if (Active?.Model is not { Places: { } places } env
            || !WindowPlaces.ShouldArrange(env.PlaceOnEnter, WindowPlaces.FullscreenInFront(), places.Count)) return;
        var until = DateTime.UtcNow + EnterGrace;
        foreach (var pin in PinGroups.Flatten(env.Items).Where(p => !p.Separator)) arrivals.Expect(pin, places, until);
        OnArrivals();
    }

    public void ExpectWindows(AppTile app)
    {
        if (app.Pin is { } pin && Active?.Model.Places is { } places) arrivals.Expect(pin, places, DateTime.UtcNow + LaunchGrace);
    }

    public void ForgetArranged()
    {
        arrivals.Clear();
        arranged.Clear();
    }

    void OnArrivals()
    {
        if (arrivals.Empty) return;
        var arrived = arrivals.Arrived(PinGroups.Flatten(main.Always.Model.Items.Concat(Active?.Model.Items ?? [])), tracker.Windows, DateTime.UtcNow);
        if (arrived.Count == 0) return;
        if (!WindowPlaces.ShouldArrange(true, WindowPlaces.FullscreenInFront(), arrived.Count))
        {
            arrivals.Clear();
            return;
        }
        var moved = arrived.SelectMany(a => WindowPlaces.Arrange([a.Pin], [a.Place], [a.Window])).ToList();
        if (moved.Count == 0) return;
        arranged.AddRange(moved);
        main.ReportArranged(arranged.ToList());
    }

    public async Task SwitchByAsync(int delta)
    {
        if (screen is null)
        {
            await main.SwitchByAsync(delta);
            return;
        }
        if (main.Presets.Count == 0) return;
        var index = Math.Max(0, main.Presets.IndexOf(Active!));
        Pick(main.Presets[((index + delta) % main.Presets.Count + main.Presets.Count) % main.Presets.Count]);
    }

    public void Pick(PresetViewModel preset)
    {
        if (screen is null)
        {
            _ = main.ApplyAsync(preset, auto: false);
            return;
        }
        Options.SetScreenEnvironment(screen, preset.Id);
        Followed();
    }

    void OnMedia()
    {
        if (MediaSessions.Shared.Current is not null) Rebuild();
        else
        {
            musicGrace.Stop();
            musicGrace.Start();
        }
    }

    public void RefreshMic()
    {
        foreach (var mic in widgets.Values.OfType<MicWidget>()) mic.Refresh();
    }

    void OnSiteIcon(string appId)
    {
        var stale = cache.Where(p => p.Value is AppTile { Pin.AppId: var id } && id == appId).ToList();
        foreach (var (key, tile) in stale)
        {
            cache.Remove(key);
            (tile as IDisposable)?.Dispose();
        }
        if (stale.Count > 0) Rebuild();
    }

    bool cs2Shown;

    void OnCs2()
    {
        var present = Cs2Gsi.Shared.Present;
        if (present == cs2Shown) return;
        cs2Shown = present;
        Rebuild();
    }

    bool MusicHidden =>MediaSessions.Shared.Current is null && !musicGrace.IsEnabled;

    bool OpensActive(AppWindow w) => main.Active is { } active && ProgramTrigger.Opens(active.Model, w.Exe);

    bool IsShared(AppWindow w)
    {
        var pins = PinGroups.Flatten(main.Always.Model.Items);
        if (always.Count != pins.Count) always = pins.Select(p => AppMatch.For(p)).ToList();
        return always.Any(m => m.Matches(w));
    }

    IEnumerable<AppWindow> WindowsHere()
    {
        if (onlyScreen is null || global::System.Windows.Forms.Screen.AllScreens.FirstOrDefault(s => s.DeviceName == onlyScreen) is not { } target)
            return tracker.Windows;
        var b = target.Bounds;
        var monitor = Native.MonitorFromPoint(new Native.Point { X = b.Left + b.Width / 2, Y = b.Top + b.Height / 2 }, 2);
        return tracker.Windows.Where(w => Native.MonitorFromWindow(w.Handle, 2) == monitor);
    }

    public void Rebuild()
    {
        var desired = new List<DockTile>();
        if (SystemVisible) desired.Add(start);

        var pinned = new List<AppTile>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var members = new Dictionary<PinItem, List<PinItem>>(ReferenceEqualityComparer.Instance);
        bool Show(PinItem p)
        {
            if (p.Group is not { } all) return p.Exists && seen.Add(KeyOf(p));
            members[p] = all.Where(m => m.Exists && seen.Add(KeyOf(m))).ToList();
            return members[p].Count > 0;
        }
        var pins = PinBuilder.Shown(main.Always.Model.Items.Concat(Active?.Model.Items ?? []), Show);
        var groups = new List<GroupTile>();
        for (var at = 0; at < pins.Count; at++)
        {
            if (pins[at].Separator)
            {
                desired.Add(Divider(at, pins[at]));
                continue;
            }
            if (pins[at].Group is not null)
            {
                var group = GroupFor(at, pins[at], members[pins[at]].Select(m => Pinned(KeyOf(m), m)).ToList());
                groups.Add(group);
                pinned.AddRange(group.Members);
                desired.Add(group);
                continue;
            }
            var tile = Pinned(KeyOf(pins[at]), pins[at]);
            pinned.Add(tile);
            desired.Add(tile);
        }

        var assigned = pinned.ToDictionary(t => t, _ => new List<AppWindow>());
        var loose = new List<(string Key, List<AppWindow> Windows)>();
        foreach (var w in WindowsHere())
        {
            if ((pinned.FirstOrDefault(t => t.Matches(w)) ?? pinned.FirstOrDefault(t => t.Hosts(w))) is { } owner)
            {
                assigned[owner].Add(w);
                continue;
            }
            var key = "run:" + (w.AppId ?? w.Exe ?? w.Handle.ToString()).ToLowerInvariant();
            if (loose.FirstOrDefault(g => g.Key == key) is { Windows: { } group }) group.Add(w);
            else loose.Add((key, [w]));
        }

        StackAlike(loose);
        var running = loose.Select(g => (AppTile)Get(g.Key, () => RunningTile(g.Key, g.Windows[0]))).ToList();
        if (running.Count > 0) desired.Add(Get("sep:run", () => new SeparatorTile("sep:run")));
        desired.AddRange(running);
        if (pinned.Count == 0 && running.Count == 0) desired.Add(hint);

        var foreground = tracker.Foreground;
        foreach (var (tile, list) in assigned.Select(p => (p.Key, p.Value)).Concat(running.Select((t, i) => (t, loose[i].Windows))))
        {
            if (!tile.Windows.SequenceEqual(list)) tile.Windows = list;
            tile.IsFocused = list.Any(w => w.Handle == foreground);
            if (!tile.IsFolder) tile.Badge = BadgeOf(tile);
        }
        foreach (var group in groups) group.Fill(group.Members);

        var env = Active;
        var count = new Dictionary<string, int>();
        var shown = VisibleWidgets(env?.Model.ShownWidgets ?? [new WidgetSpec()], SystemVisible)
            .Select(w => Widget(env?.Id ?? "", count[w.Spec.Kind] = count.GetValueOrDefault(w.Spec.Kind) + 1, w.Spec))
            .Where(w => !(w is MusicWidget && MusicHidden) && !(w is Cs2Widget { Active: false }))
            .ToList();
        KeepAlerting(env?.Id);
        if (shown.Count > 0) desired.Add(Get("sep:widgets", () => new SeparatorTile("sep:widgets")));
        desired.AddRange(shown);
        var resized = shown.Count(w => w.TakeResize()) > 0;
        var clipping = shown.Any(w => w is ClipboardWidget);
        if (clipping != listening)
        {
            listening = clipping;
            if (clipping) ClipHistory.Shared.Hold();
            else ClipHistory.Shared.Release();
        }

        var keepsAwake = shown.Any(w => w is KeepAwakeWidget);
        if (keepsAwake != awaking)
        {
            awaking = keepsAwake;
            if (awaking) KeepAwake.Shared.Hold();
            else KeepAwake.Shared.Release();
        }

        KeepMetering();

        if (SystemVisible)
        {
            desired.Add(Get("sep:system", () => new SeparatorTile("sep:system")));
            desired.Add(system);
        }

        var theme = DockTheme.Find(Options.Theme, Options.Custom);
        foreach (var tile in desired.OfType<AppTile>().Concat(groups.SelectMany(g => g.Members))) tile.Restyle(Options.IconStyle, theme, env?.Model.Accent ?? "#FFB547");

        Sync(desired);
        if (resized) Options.Retemplate();
        if (shown.Any(w => !lastShown.Contains(w))) Wake();
    }

    int BadgeOf(AppTile tile)
    {
        var stored = Badges.For(tile.BadgeIds);
        var titled = tile.Windows.Select(w => Badges.FromTitle(w.Title)).DefaultIfEmpty(0).Max();
        if (Math.Max(stored, titled) is var count and > 0) return count;
        return tile.Windows.Any(w => tracker.WantsAttention(w.Handle)) ? Badges.Dot : stored;
    }

    static void StackAlike(List<(string Key, List<AppWindow> Windows)> groups)
    {
        for (var i = groups.Count - 1; i > 0; i--)
        {
            var w = groups[i].Windows[0];
            if (w.Exe is not { } exe || IsPackaged(w)) continue;
            for (var j = 0; j < i; j++)
            {
                var other = groups[j].Windows[0];
                if (other.Exe is not { } otherExe || IsPackaged(other) || exe.Equals(otherExe, StringComparison.OrdinalIgnoreCase)) continue;
                if (!AppMatch.SameProgramFolder(exe, otherExe) || ShellIcons.Fingerprint(exe) is not { } print || print != ShellIcons.Fingerprint(otherExe)) continue;
                groups[j].Windows.AddRange(groups[i].Windows);
                groups.RemoveAt(i);
                break;
            }
        }
    }

    static bool IsPackaged(AppWindow w) => w.AppId?.Contains('!') == true;

    public static List<(WidgetSpec Spec, int Index)> VisibleWidgets(IReadOnlyList<WidgetSpec> specs, bool systemClock) =>
        specs.Select((spec, index) => (spec, index)).Where(w => !(systemClock && w.spec.Kind == WidgetSpec.Clock)).ToList();

    void Sync(List<DockTile> desired)
    {
        var changed = false;
        for (var i = 0; i < desired.Count; i++)
        {
            if (i < Tiles.Count && ReferenceEquals(Tiles[i], desired[i])) continue;
            var j = -1;
            for (var k = i + 1; k < Tiles.Count; k++)
                if (ReferenceEquals(Tiles[k], desired[i])) { j = k; break; }
            if (j >= 0) Tiles.Move(j, i);
            else Tiles.Insert(i, desired[i]);
            changed = true;
        }
        while (Tiles.Count > desired.Count)
        {
            Tiles.RemoveAt(Tiles.Count - 1);
            changed = true;
        }

        var keep = desired.Select(t => t.Key).ToHashSet();
        var live = PinGroups.Flatten(main.Always.Model.Items.Concat(main.Presets.SelectMany(p => p.Model.Items))).ToHashSet(ReferenceEqualityComparer.Instance);
        foreach (var gone in cache.Where(p => !keep.Contains(p.Key) && (p.Key.StartsWith("run:") || p.Value is AppTile { Pin: { } pin } && !live.Contains(pin))).ToList())
        {
            cache.Remove(gone.Key);
            (gone.Value as IDisposable)?.Dispose();
        }
        if (changed) Layout?.Invoke();
    }

    DockTile Get(string key, Func<DockTile> make)
    {
        if (!cache.TryGetValue(key, out var tile)) cache[key] = tile = make();
        return tile;
    }

    SeparatorTile Divider(int at, PinItem pin)
    {
        var key = "sep:pin:" + at;
        if (cache.TryGetValue(key, out var hit) && hit is SeparatorTile { Pin: var known } tile && ReferenceEquals(known, pin)) return tile;
        var fresh = new SeparatorTile(key, pin);
        cache[key] = fresh;
        return fresh;
    }

    GroupTile GroupFor(int at, PinItem pin, List<AppTile> members)
    {
        var key = "grp:" + at;
        if (cache.TryGetValue(key, out var hit) && hit is GroupTile { Pin: var known } tile && ReferenceEquals(known, pin))
        {
            tile.Fill(members);
            return tile;
        }
        var fresh = new GroupTile(key, pin);
        fresh.Fill(members);
        cache[key] = fresh;
        return fresh;
    }

    AppTile Pinned(string key, PinItem pin)
    {
        if (cache.TryGetValue(key, out var hit) && hit is AppTile { Pin: var known } tile && ReferenceEquals(known, pin) && tile.Name == pin.Name && tile.PinIcon == pin.CustomIcon) return tile;
        (hit as IDisposable)?.Dispose();
        var fresh = PinTile(key, pin);
        cache[key] = fresh;
        return fresh;
    }

    WidgetTile Widget(string env, int nth, WidgetSpec spec)
    {
        var key = $"widget:{env}:{spec.Kind}:{nth}";
        if (widgets.TryGetValue(key, out var w)) w.Apply(spec);
        else
        {
            widgets[key] = w = WidgetTile.Create(key, spec);
            w.Alert += text => Announce(text, false);
            w.Confirmed += text => Announce(text, true);
            w.Woke += _ => Wake();
            w.Edited += OnEdited;
            if (w is IntervalWidget interval) interval.Chimed += () => sound.Ring(main.Dock.Sound, false, DateTime.Now);
            w.Tick(DateTime.Now);
            w.RefreshFace();
        }
        return w;
    }

    public static IEnumerable<(string Env, int Nth, WidgetSpec Spec)> Alerting(IEnumerable<Preset> presets) =>
        presets.SelectMany(p => (p.Widgets ?? [])
            .Where(w => w.Kind is WidgetSpec.Reminders or WidgetSpec.Timer or WidgetSpec.Interval)
            .GroupBy(w => w.Kind)
            .SelectMany(kind => kind.Select((spec, i) => (p.Id, i + 1, spec))));

    void KeepAlerting(string? env)
    {
        var live = new HashSet<WidgetSpec>(ReferenceEqualityComparer.Instance);
        foreach (var (id, nth, spec) in Alerting(main.Presets.Select(p => p.Model)))
        {
            live.Add(spec);
            if (!owner || id == env) continue;
            if (!widgets.TryGetValue($"widget:{id}:{spec.Kind}:{nth}", out var known) || !ReferenceEquals(known.Spec, spec)) Widget(id, nth, spec);
        }
        foreach (var gone in widgets.Where(w => w.Value is ReminderWidget or TimerWidget or IntervalWidget && !live.Contains(w.Value.Spec)).ToList())
        {
            gone.Value.Dispose();
            widgets.Remove(gone.Key);
        }
    }

    public int? Neighbor(WidgetTile widget, int delta)
    {
        if (Active?.Model.Widgets is not { } list) return null;
        var at = list.IndexOf(widget.Spec);
        if (at < 0) return null;
        var to = at + delta;
        while (to >= 0 && to < list.Count && SystemVisible && list[to].Kind == WidgetSpec.Clock) to += delta;
        return to >= 0 && to < list.Count ? to : null;
    }

    public void MoveWidget(WidgetTile widget, int delta)
    {
        if (Neighbor(widget, delta) is not { } to) return;
        var list = Active!.Model.Widgets!;
        var at = list.IndexOf(widget.Spec);
        (list[at], list[to]) = (list[to], list[at]);
        OnEdited(widget);
        Rebuild();
    }

    public void PlaceWidget(WidgetTile widget, WidgetTile? before)
    {
        if (Active?.Model.Widgets is not { } list || list.IndexOf(widget.Spec) is var at && at < 0) return;
        var order = list.ToList();
        list.RemoveAt(at);
        list.Insert(before is not null && list.IndexOf(before.Spec) is >= 0 and var to ? to : list.Count, widget.Spec);
        if (list.SequenceEqual(order)) return;
        OnEdited(widget);
        Rebuild();
    }

    void OnEdited(WidgetTile widget)
    {
        if (main.Presets.FirstOrDefault(p => p.Model.Widgets?.Contains(widget.Spec) == true) is not { } owner) return;
        dirty.Add(owner);
        persist.Stop();
        persist.Start();
    }

    void Persist()
    {
        persist.Stop();
        foreach (var p in dirty) main.SaveQuietly(p);
        dirty.Clear();
    }

    public void ReportPower(PowerEvent result)
    {
        if (result == PowerEvent.Warn && !Power.BusyFullScreen())
        {
            sound.Ring(main.Dock.Sound, false, DateTime.Now);
            return;
        }
        Announce(Loc.T(result switch
        {
            PowerEvent.Warn => "powerWarn",
            PowerEvent.Missed => "powerMissed",
            PowerEvent.Postponed => "powerPostponed",
            _ => "powerRefused"
        }), false);
    }

    void Announce(string text, bool confirmation)
    {
        sound.Ring(main.Dock.Sound, confirmation, DateTime.Now);
        main.Notify(text);
    }

    AppTile PinTile(string key, PinItem pin)
    {
        var folder = pin.IsFolder ? new FolderStack(pin.ResolvedTarget!, main.Settings) : null;
        return new AppTile(key, pin.Name, ShellIcons.ForPin(pin, IconPixels), pin, AppMatch.For(pin), folder);
    }

    static AppTile RunningTile(string key, AppWindow w)
    {
        var packaged = w.AppId is { } id && id.Contains('!');
        var icon = (packaged ? ShellIcons.ForAppId(w.AppId!, IconPixels) : null)
                   ?? (w.Exe is { } exe && !exe.EndsWith("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase) ? ShellIcons.ForPath(exe, IconPixels) : null);
        var name = (packaged ? ShellIcons.NameForAppId(w.AppId!) : null) ?? Describe(w.Exe) ?? w.Title;
        var match = AppMatch.Empty();
        if (w.AppId is { } appId) match.Ids.Add(appId);
        if (w.Exe is { } path) match.Exes.Add(path);
        return new AppTile(key, name, icon, null, match) { Exe = w.Exe, AppId = w.AppId };
    }

    static string? Describe(string? exe)
    {
        if (exe is null || !File.Exists(exe)) return null;
        try
        {
            var info = FileVersionInfo.GetVersionInfo(exe);
            return string.IsNullOrWhiteSpace(info.FileDescription) ? Path.GetFileNameWithoutExtension(exe) : info.FileDescription.Trim();
        }
        catch (FileNotFoundException) { return Path.GetFileNameWithoutExtension(exe); }
    }

    static string KeyOf(PinItem pin) => "pin:" + pin.Identity;

    public static bool Overdue(DateTime now, DateTime due, DateTime last) => now >= due || now < last;

    void Tick(bool all = false)
    {
        var now = DateTime.Now;
        var last = ticked;
        ticked = now;
        var shown = Options.Enabled && !offScreen && !Locked ? Tiles.OfType<WidgetTile>().ToHashSet() : [];
        var next = DateTime.MaxValue;
        foreach (var w in widgets.Values.ToList())
        {
            var visible = shown.Contains(w);
            if (!w.KeepsTime && !visible) continue;
            if (all || Overdue(now, w.DueAt, last) || visible && !lastShown.Contains(w))
            {
                w.Tick(now);
                w.DueAt = w.Due(now);
                if (visible) w.RefreshFace();
            }
            if (w.DueAt < next) next = w.DueAt;
        }
        lastShown.Clear();
        lastShown.UnionWith(shown);

        if (SystemVisible && !offScreen && !Locked)
        {
            if (all || Overdue(now, systemDue, last))
            {
                system.Tick(now);
                systemDue = system.Due(now);
            }
            if (systemDue < next) next = systemDue;
        }
        else systemDue = DateTime.MinValue;

        if (owner)
        {
            if (shell.TaskbarHidden && Overdue(now, nextEnforce, last))
            {
                nextEnforce = now.AddSeconds(30);
                shell.Enforce();
            }
            if (Overdue(now, nextTaskbarCheck, last))
            {
                nextTaskbarCheck = now.AddSeconds(10);
                var hides = ShellGuard.TaskbarAutoHides();
                if (hides != taskbarAutoHides)
                {
                    taskbarAutoHides = hides;
                    Rebuild();
                }
            }
            var housekeeping = shell.TaskbarHidden && nextEnforce < nextTaskbarCheck ? nextEnforce : nextTaskbarCheck;
            if (housekeeping < next) next = housekeeping;
        }

        tick.Stop();
        if (next == DateTime.MaxValue) return;
        var wait = next - DateTime.Now + TimeSpan.FromMilliseconds(15);
        tick.Interval = wait < TimeSpan.FromMilliseconds(15) ? TimeSpan.FromMilliseconds(15) : wait > TimeSpan.FromHours(1) ? TimeSpan.FromHours(1) : wait;
        tick.Start();
    }

    public void Pin(AppTile tile, bool everywhere)
    {
        var item = tile.AppId is { } id && id.Contains('!')
            ? new PinItem
            {
                Name = tile.Name,
                Target = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"),
                Args = @"shell:AppsFolder\" + id,
                AppId = id,
                Icon = IconFiles.FromParsingName("store-" + id, @"shell:AppsFolder\" + id)
            }
            : tile.Exe is { } exe ? WebApp(tile, exe) ?? new PinItem { Name = tile.Name, Target = exe } : null;
        if (item is null) return;
        var target = everywhere ? main.Always : Active;
        if (target is not null) main.AddPrograms(target, [item]);
    }

    static PinItem? WebApp(AppTile tile, string browser) =>
        tile.Windows.Count > 0 && ShellLinks.WindowRelaunch(tile.Windows[0].Handle) is { } relaunch
            ? WebApps.Pin(browser, relaunch, tile.Name, PinBuilder.LibraryDir)
            : null;

    public Action? Unpin(AppTile tile, bool everywhere)
    {
        var target = everywhere ? main.Always : Active;
        if (target is null || Find(target, tile) is not { } item) return null;
        if (item.Group is { } members)
        {
            var member = members.First(m => KeyOf(m) == tile.Key);
            var restore = PinGroups.Snapshot(target.Model.Items, target.ReplaceItems);
            var next = PinGroups.Leave(target.Model.Items, item, member)!;
            next.Remove(member);
            target.ReplaceItems(next);
            return restore;
        }
        if (target.PinOf(item) is not { } pin) return null;
        var back = target.Detach(pin);
        return () => { if (Find(target, tile) is null) back(); };
    }

    public static IEnumerable<AppTile> Apps(IEnumerable<DockTile> tiles) =>
        tiles.SelectMany(t => t is GroupTile group ? group.Members : t is AppTile app ? [app] : Enumerable.Empty<AppTile>());

    public static AppTile? NthApp(IEnumerable<DockTile> tiles, int n) => Apps(tiles).Skip(n - 1).FirstOrDefault();

    public static DockTile Holder(IEnumerable<DockTile> tiles, AppTile app) =>
        tiles.FirstOrDefault(t => t is GroupTile group && group.Members.Contains(app)) ?? app;

    public void SeparatorAfter(AppTile tile)
    {
        var group = IsAlwaysPinned(tile) ? main.Always : Active;
        if (group is null || Find(group, tile) is not { } item) return;
        group.InsertItem(new PinItem { Separator = true }, group.Model.Items.IndexOf(item) + 1);
    }

    public Action? RemoveSeparator(PinItem separator)
    {
        foreach (var group in new[] { main.Always }.Concat(main.Presets))
        {
            if (group.PinOf(separator) is not { } pin) continue;
            return group.Detach(pin);
        }
        return null;
    }

    public bool CanGroupWithNext(AppTile tile)
    {
        var group = IsAlwaysPinned(tile) ? main.Always : Active;
        return group is not null && Find(group, tile) is { } item && PinGroups.CanJoin(group.Model.Items, group.Model.Items.IndexOf(item));
    }

    public Action? GroupWithNext(AppTile tile)
    {
        var group = IsAlwaysPinned(tile) ? main.Always : Active;
        if (group is null || Find(group, tile) is not { } item || !PinGroups.CanJoin(group.Model.Items, group.Model.Items.IndexOf(item))) return null;
        var back = PinGroups.Snapshot(group.Model.Items, group.ReplaceItems);
        group.ReplaceItems(PinGroups.Join(group.Model.Items, group.Model.Items.IndexOf(item)));
        return back;
    }

    public Action? LeaveGroup(AppTile member)
    {
        if (member.Pin is not { } pin) return null;
        foreach (var group in new[] { main.Always }.Concat(main.Presets))
        {
            if (group.Model.Items.FirstOrDefault(g => g.Group?.Contains(pin) == true) is not { } owner) continue;
            var back = PinGroups.Snapshot(group.Model.Items, group.ReplaceItems);
            if (PinGroups.Leave(group.Model.Items, owner, pin) is not { } next) return null;
            group.ReplaceItems(next);
            return back;
        }
        return null;
    }

    public Action? Ungroup(GroupTile tile)
    {
        foreach (var group in new[] { main.Always }.Concat(main.Presets))
        {
            if (!group.Model.Items.Contains(tile.Pin)) continue;
            if (PinGroups.Ungroup(group.Model.Items, tile.Pin) is not { } next) return null;
            var back = PinGroups.Snapshot(group.Model.Items, group.ReplaceItems);
            group.ReplaceItems(next);
            return back;
        }
        return null;
    }

    public void Move(DockTile tile, DockTile? before)
    {
        var always = ItemOf(main.Always, tile) is not null;
        var group = always ? main.Always : Active;
        if (group is null || ItemOf(group, tile) is not { } item) return;
        var next = before is null || ItemOf(main.Always, before) is not null != always ? null : ItemOf(group, before);
        group.Place(item, next, atStart: before is not null && next is null && group != main.Always);
    }

    static PinItem? ItemOf(PresetViewModel group, DockTile tile) => tile switch
    {
        GroupTile { Pin: var pin } => group.Model.Items.FirstOrDefault(p => ReferenceEquals(p, pin)),
        AppTile app => Find(group, app),
        _ => null
    };

    static PinItem? Find(PresetViewModel group, AppTile tile) =>
        group.Model.Items.FirstOrDefault(p => p.Group is { } members ? members.Any(m => KeyOf(m) == tile.Key) : KeyOf(p) == tile.Key);

    public bool IsAlwaysPinned(AppTile tile) => Find(main.Always, tile) is not null;

    public void Dispose()
    {
        Persist();
        tick.Stop();
        musicGrace.Stop();
        system.Woke -= Wake;
        system.Dispose();
        foreach (var widget in widgets.Values) widget.Dispose();
        if (owner) tracker.TaskbarShown -= OnTaskbarShown;
        MediaSessions.Shared.Changed -= OnMedia;
        Cs2Gsi.Shared.Changed -= OnCs2;
        Badges.Changed -= Rebuild;
        SiteIcons.Saved -= OnSiteIcon;
        Microsoft.Win32.SystemEvents.SessionSwitch -= OnSession;
        tracker.Changed -= Rebuild;
        tracker.Changed -= OnArrivals;
        if (owner) tracker.Changed -= main.Evaluate;
        tracker.Reshaped -= OnReshaped;
        main.PropertyChanged -= OnMain;
        main.PresetChanged -= OnPreset;
        main.Flushing -= Persist;
        main.Presets.CollectionChanged -= OnPresets;
        main.Dock.Changed -= OnOption;
        Loc.Instance.PropertyChanged -= OnLanguage;
        if (listening) ClipHistory.Shared.Release();
        if (awaking) KeepAwake.Shared.Release();
        if (measuring) UsageMeter.Shared.Release();
        if (owner) tracker.Dispose();
        foreach (var d in cache.Values.OfType<IDisposable>()) d.Dispose();
    }
}
