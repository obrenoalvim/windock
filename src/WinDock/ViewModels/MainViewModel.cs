using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinDock.Models;
using WinDock.Services;

namespace WinDock.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    static readonly string[] Palette = ["#FFB547", "#7C5CFF", "#3DDC97", "#FF6B8A", "#3B9EFF", "#FF8A3D"];

    readonly PresetStore store;
    readonly TaskbarService taskbar;
    readonly DispatcherTimer tick = new() { Interval = TimeSpan.FromSeconds(5) };
    ProgramTrigger triggers = new();
    (PresetViewModel Preset, bool Auto)? pending;
    string? lastScheduledId;
    bool scheduleStarted;
    long lastMinute = -1;
    (PresetViewModel Preset, int Index, bool Active, string? Fallback)? deleted;

    public MainViewModel(PresetStore store, TaskbarService taskbar, Settings settings)
    {
        this.store = store;
        this.taskbar = taskbar;
        Settings = settings;
        Dock = new DockOptions(settings);
        PinTaskbar = PinTaskbarAsync;
        Always = new PresetViewModel(new Preset { Id = "always", Name = "Always pinned", Items = settings.AlwaysPinned, Widgets = [] }, 0, Save);
        tick.Tick += (_, _) => Tick(DateTime.Now);
        Presets.CollectionChanged += (_, e) =>
        {
            if (outputs is null || e.NewItems is null) return;
            foreach (PresetViewModel preset in e.NewItems) preset.ShowOutputs(outputs);
        };
    }

    public Settings Settings { get; }
    public DockOptions Dock { get; }
    public PresetStore Store => store;
    public ObservableCollection<PresetViewModel> Presets { get; } = [];
    public PresetViewModel Always { get; }
    public Func<IReadOnlyList<AppWindow>> OpenWindows { get; set; } = () => [];

    readonly List<string> early = [];
    Action<string>? notice;

    public event Action<string>? Notice
    {
        add
        {
            notice += value;
            if (value is null || early.Count == 0) return;
            var waiting = string.Join('\n', early);
            early.Clear();
            value(waiting);
        }
        remove => notice -= value;
    }
    public event Action<PresetViewModel>? PresetChanged;
    public event Action? RestartRequested;
    public event Action? Flushing;
    public Func<string, string?> PickSavePath { get; set; } = _ => null;
    public Func<string?> PickOpenPath { get; set; } = () => null;
    public Func<Preset, bool> ConfirmImport { get; set; } = _ => false;
    public ObservableCollection<RestoreChoice> Copies { get; } = [];
    public bool HasCopies => Copies.Count > 0;
    public bool CanUndo => SafeFile.CanUndo;
    public bool CanUndoDelete => deleted is not null;

    [ObservableProperty] string status = "";
    [ObservableProperty] string nextText = "";
    [ObservableProperty] PresetViewModel? active;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    bool isBusy;

    public bool IsIdle => !IsBusy;

    public void Notify(string text)
    {
        if (notice is null) early.Add(text);
        else notice(text);
    }

    public void SaveQuietly(PresetViewModel p) => store.Save(p.Model);

    public event Action<int, Action>? Arranged;

    public void SavePlaces(PresetViewModel preset)
    {
        var places = WindowPlaces.Capture(Always.Model.Items, preset.Model.Items, OpenWindows());
        if (places.Count == 0)
        {
            Notify(Loc.T("placeNothing"));
            return;
        }
        preset.Model.Places = WindowPlaces.Merge(preset.Model.Places, places, preset.Model.Items);
        store.Save(preset.Model);
        preset.RefreshPlaces();
        Notify(Loc.F("placeSaved", places.Count));
    }

    public void ForgetPlaces(PresetViewModel preset)
    {
        preset.Model.Places = null;
        store.Save(preset.Model);
        preset.RefreshPlaces();
    }

    public void ArrangeWindows(PresetViewModel preset)
    {
        if (preset.Model.Places is not { } places) return;
        var moved = WindowPlaces.Arrange([.. Always.Model.Items, .. preset.Model.Items], places, OpenWindows());
        if (moved.Count == 0) Notify(Loc.T("placeNone"));
        ReportArranged(moved);
    }

    public void ReportArranged(IReadOnlyList<MovedWindow> moved)
    {
        if (moved.Count > 0) Arranged?.Invoke(moved.Count, () => WindowPlaces.Undo(moved));
    }

    public Func<Preset, Task> PinTaskbar { get; set; }
    public DesktopHooks Desktop { get; set; } = EnvironmentLook.Windows;
    public Task Looks { get; private set; } = Task.CompletedTask;
    IReadOnlyList<AudioDevice>? outputs;

    public Task EnterEnvironmentAsync(Preset model) =>
        model.Wallpaper is null && model.Output is null ? Looks : QueueLook(() => EnvironmentLook.Apply(model, Settings, Desktop));

    Task QueueLook(Func<IReadOnlyList<string>> work) => Looks = RunAfter(Looks, work);

    async Task RunAfter(Task previous, Func<IReadOnlyList<string>> work)
    {
        await previous;
        try
        {
            var notes = await EnvironmentLook.RunAsync(work);
            Settings.Save();
            OnPropertyChanged(nameof(CanRestoreWallpaper));
            foreach (var note in notes) Notify(note);
        }
        catch (Exception e) { App.Log(e); }
    }

    public void RefreshOutputs()
    {
        outputs = Desktop.Outputs();
        foreach (var preset in Presets) preset.ShowOutputs(outputs);
    }

    public void SetWallpaper(PresetViewModel preset, string? path)
    {
        if (path is null || EnvironmentLook.UsableImage(path)) preset.WallpaperPath = path;
        else Notify(Loc.T("lookBadImage"));
    }

    public void UseCurrentWallpaper(PresetViewModel preset) => SetWallpaper(preset, Desktop.ReadWallpaper().Values.FirstOrDefault(p => p.Length > 0) ?? "");

    public bool CanRestoreWallpaper => Settings.OriginalWallpaper is not null;

    public Task RestoreWallpaperAsync() => QueueLook(() => EnvironmentLook.RestoreWallpaper(Settings, Desktop));

    public bool AutoSwitch
    {
        get => Settings.AutoSwitch;
        set { Settings.AutoSwitch = value; Settings.Save(); OnPropertyChanged(); }
    }

    public bool NotifySwitch
    {
        get => Settings.Notify;
        set { Settings.Notify = value; Settings.Save(); OnPropertyChanged(); }
    }

    public void Start()
    {
        Reload();
        tick.Start();
        Tick(DateTime.Now);
        updates.Tick += async (_, _) => await CheckUpdatesAsync();
        updates.Start();
        _ = FirstUpdateCheckAsync();
    }

    readonly System.Windows.Threading.DispatcherTimer updates = new() { Interval = TimeSpan.FromHours(6) };

    async Task FirstUpdateCheckAsync()
    {
        await Task.Delay(TimeSpan.FromSeconds(20));
        await CheckUpdatesAsync();
    }

    public async Task CheckUpdatesAsync()
    {
        if (!Settings.CheckUpdates || await Updates.LatestAsync() is not { } latest) return;
        if (latest <= Updates.Current)
        {
            Dock.NewVersion = null;
            return;
        }
        var text = latest.ToString(3);
        Dock.NewVersion = text;
        if (Settings.UpdateSeen == text) return;
        Settings.UpdateSeen = text;
        Settings.Save();
        Notify(Loc.F("updateAvailable", text));
    }

    public void Reload()
    {
        Presets.Clear();
        var loaded = store.Load();
        for (var i = 0; i < loaded.Count; i++) Presets.Add(new PresetViewModel(loaded[i], i + 1, Save));
        if (store.Seeded) AdoptCurrentTaskbar();
        foreach (var p in Presets) p.RemoveDuplicates();
        Always.RemoveDuplicates();
        if (!Settings.SyncTaskbar && Presets.All(p => p.Id != Settings.ActiveId))
            Settings.ActiveId = (ScheduledNow() ?? Presets.FirstOrDefault())?.Id;
        MarkActive();
        scheduleStarted = false;
        lastMinute = -1;
        triggers = new ProgramTrigger();
    }

    PresetViewModel? ScheduledNow()
    {
        var scheduled = ScheduleResolver.At(Presets.Select(p => p.Model), DateTime.Now);
        return Presets.FirstOrDefault(p => p.Model == scheduled);
    }

    void AdoptCurrentTaskbar()
    {
        Always.ReplaceItems(PinBuilder.Import(taskbar.Capture()));
        if ((ScheduledNow() ?? Presets.FirstOrDefault()) is { } target) SetActive(target.Id);
    }

    void MarkActive()
    {
        foreach (var p in Presets) p.IsActive = p.Id == Settings.ActiveId;
        Active = Presets.FirstOrDefault(p => p.IsActive);
    }

    bool SetActive(string? id)
    {
        var entered = id != Settings.ActiveId;
        var previous = Settings.ActiveId;
        Settings.ActiveId = id;
        var saved = true;
        try { Settings.Save(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            saved = false;
            Status = Loc.F("failed", e.Message);
            Notify(Status);
            if (previous is null || Presets.Any(p => p.Id == previous))
            {
                Settings.ActiveId = previous;
                return false;
            }
        }
        MarkActive();
        if (entered && Active is { } now) _ = EnterEnvironmentAsync(now.Model);
        return saved;
    }

    void Save(PresetViewModel p)
    {
        if (p == Always) Settings.Save();
        else store.Save(p.Model);
        RefreshNext(DateTime.Now);
        PresetChanged?.Invoke(p);
    }

    [RelayCommand]
    async Task Apply(PresetViewModel preset) => await ApplyAsync(preset, auto: false);

    bool CanApply(PresetViewModel preset) => !Settings.SyncTaskbar || preset.HasItems;

    bool CanApplyModel(Preset model) => CanApply(Presets.First(p => p.Model == model));

    public async Task ApplyAsync(PresetViewModel preset, bool auto)
    {
        if (!auto && preset.Id != Settings.ActiveId) triggers.ManualSwitch();
        if (!Settings.SyncTaskbar)
        {
            if (IsBusy || preset.Id == Settings.ActiveId) return;
            if (!SetActive(preset.Id)) return;
            Status = Loc.F("environmentNow", preset.Model.Name);
            if (auto && Settings.Notify) notice?.Invoke($"{preset.Glyph}  {preset.Model.Name}");
            return;
        }
        if (IsBusy)
        {
            pending = (preset, auto);
            return;
        }
        if (!preset.HasItems)
        {
            notice?.Invoke(Loc.F("noPrograms", preset.Model.Name));
            return;
        }

        IsBusy = true;
        Status = Loc.F("switching", preset.Model.Name);
        try
        {
            await PinTaskbar(preset.Model);
            if (SetActive(preset.Id))
            {
                Status = Loc.F("taskbarNow", preset.Model.Name);
                if (!auto || Settings.Notify) notice?.Invoke($"{preset.Glyph}  {preset.Model.Name}");
            }
        }
        catch (Exception e)
        {
            Status = Loc.F("failed", e.Message);
            notice?.Invoke(Status);
        }
        finally { IsBusy = false; }

        if (pending is var (next, nextAuto))
        {
            pending = null;
            await ApplyAsync(next, nextAuto);
        }
    }

    async Task PinTaskbarAsync(Preset model)
    {
        taskbar.BackupOnce();
        var current = taskbar.Capture();
        var built = PinBuilder.Build(model, current, Settings.AlwaysPinned);
        if (!TaskbarService.SamePins(current, built)) await Task.Run(() => taskbar.Apply(built));
    }

    public async Task ApplyIndexAsync(int index)
    {
        if (index >= 0 && index < Presets.Count) await ApplyAsync(Presets[index], auto: false);
    }

    public async Task RestoreOriginalAsync()
    {
        if (IsBusy || taskbar.LoadBackup() is not { } original)
        {
            notice?.Invoke(Loc.T("noBackup"));
            return;
        }
        IsBusy = true;
        Status = Loc.T("restoring");
        try
        {
            await Task.Run(() => taskbar.Apply(original));
            if (Settings.SyncTaskbar && !SetActive(null)) return;
            Status = Loc.T("restored");
        }
        catch (Exception e) { Status = Loc.F("failed", e.Message); }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    async Task RestoreOriginal() => await RestoreOriginalAsync();

    [RelayCommand]
    void OpenFolder() => System.Diagnostics.Process.Start("explorer.exe", store.Dir);

    public void RefreshCopies()
    {
        Copies.Clear();
        foreach (var point in SafeFile.Days().Where(p => p.Environments > 0)) Copies.Add(new RestoreChoice(point.Day, point.Environments));
        OnPropertyChanged(nameof(HasCopies));
        OnPropertyChanged(nameof(CanUndo));
    }

    [RelayCommand]
    void RestoreCopy(RestoreChoice choice)
    {
        if (!choice.Armed)
        {
            foreach (var other in Copies) other.Armed = other == choice;
            return;
        }
        Revert(() => SafeFile.Restore(choice.Day, Flush), Loc.F("copyRestored", choice.Title), Loc.T("copyNone"));
    }

    [RelayCommand]
    void UndoRestore()
    {
        Revert(() => SafeFile.UndoRestore(Flush), Loc.T("copyUndone"), Loc.T("undoNone"));
    }

    void Flush()
    {
        Dock.Flush();
        Flushing?.Invoke();
    }

    void Revert(Func<bool> revert, string done, string none)
    {
        try
        {
            if (!revert())
            {
                Notify(none);
                return;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Notify(Loc.F("failed", e.Message));
            return;
        }
        Settings.Frozen = store.Frozen = true;
        Notify(done);
        IsBusy = true;
        RestartRequested?.Invoke();
    }

    [RelayCommand]
    void UseCurrent(PresetViewModel preset)
    {
        preset.ReplaceItems(PinBuilder.Import(taskbar.Capture()));
        if (Settings.SyncTaskbar && !SetActive(preset.Id)) return;
        Status = Loc.F("copiedCurrent", preset.Model.Name);
    }

    public async Task SwitchByAsync(int delta)
    {
        if (Presets.Count == 0) return;
        var index = Active is { } a ? Presets.IndexOf(a) : -1;
        var next = ((index + delta) % Presets.Count + Presets.Count) % Presets.Count;
        await ApplyAsync(Presets[next], auto: false);
    }

    public void AddPrograms(PresetViewModel preset, IEnumerable<PinItem> items)
    {
        var known = new HashSet<string>();
        foreach (var existing in PinGroups.Flatten(preset.Model.Items)) PinBuilder.TryAdd(known, existing);
        var fresh = new List<PinItem>();
        var skipped = 0;
        foreach (var item in items)
        {
            if (PinBuilder.TryAdd(known, item)) fresh.Add(item);
            else skipped++;
        }
        preset.AddItems(fresh);
        if (skipped > 0) Status = skipped == 1 ? Loc.T("dupOne") : Loc.F("dupMany", skipped);
    }

    public void AddTriggers(PresetViewModel preset, IEnumerable<PinItem> items)
    {
        var refused = false;
        var full = false;
        foreach (var item in items)
        {
            if (ProgramTrigger.ExeOf(item) is not { } exe) refused = true;
            else if (!preset.AddTrigger(exe) && preset.Model.Triggers?.Count >= ProgramTrigger.Max) full = true;
        }
        if (refused) Notify(Loc.T("triggerRefused"));
        if (full) Notify(Loc.T("triggerFull"));
    }

    string NewId()
    {
        var stamp = $"preset-{DateTime.Now:HHmmss}";
        var id = stamp;
        for (var n = 2; Presets.Any(p => p.Id == id); n++) id = $"{stamp}-{n}";
        return id;
    }

    string CopyName(string name)
    {
        var candidate = $"{name} {Loc.T("copySuffix")}";
        for (var n = 2; Presets.Any(p => p.Model.Name == candidate); n++)
            candidate = $"{name} {Loc.F("copyNumbered", n)}";
        return candidate;
    }

    [RelayCommand]
    void Add()
    {
        var n = Presets.Count + 1;
        var id = NewId();
        var model = new Preset
        {
            Id = id,
            Name = $"Preset {n}",
            Glyph = "⭐",
            Accent = Palette[(n - 1) % Palette.Length],
            FilePath = store.NewPath(id)
        };
        store.Save(model);
        Presets.Add(new PresetViewModel(model, n, Save));
        Status = Loc.T("presetCreated");
    }

    [RelayCommand]
    void Duplicate(PresetViewModel source)
    {
        var model = JsonSerializer.Deserialize<Preset>(JsonSerializer.Serialize(source.Model, Json.Options), Json.Options)!;
        model.Id = NewId();
        model.Name = CopyName(source.Model.Name);
        model.Schedule = [];
        model.Triggers = null;
        if (model.Widgets is { } widgets)
            foreach (var spec in widgets.Where(w => w.Kind is WidgetSpec.Stopwatch or WidgetSpec.Timer or WidgetSpec.Reminders)) spec.Text = null;
        model.FilePath = store.NewPath(model.Id);
        store.Save(model);
        Presets.Add(new PresetViewModel(model, Presets.Count + 1, Save));
        Status = Loc.F("presetCopied", model.Name);
    }

    [RelayCommand]
    void Export(PresetViewModel preset)
    {
        if (PickSavePath(PresetShare.FileName(preset.Model.Name)) is not { } path) return;
        try { File.WriteAllText(path, PresetShare.Export(preset.Model)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Notify(Loc.F("failed", e.Message));
            return;
        }
        Status = Loc.T("exported");
    }

    [RelayCommand]
    void Import()
    {
        if (PickOpenPath() is not { } path) return;
        Preset model;
        try { model = PresetShare.Load(path); }
        catch (InvalidDataException e)
        {
            Notify(e.Message);
            return;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Notify(Loc.F("failed", e.Message));
            return;
        }
        if (!ConfirmImport(model)) return;

        var id = NewId();
        model.Id = id;
        model.Name = Presets.Any(p => p.Model.Name == model.Name) ? CopyName(model.Name) : model.Name;
        model.FilePath = store.NewPath(id);
        store.Save(model);
        Presets.Add(new PresetViewModel(model, Presets.Count + 1, Save));
        RefreshNext(DateTime.Now);

        var missing = PinGroups.Flatten(model.Items).Count(i => !i.Exists && !i.Separator);
        Status = missing switch
        {
            0 => Loc.T("imported"),
            1 => Loc.T("importedMissingOne"),
            _ => Loc.F("importedMissing", missing)
        };
    }

    [RelayCommand]
    void Delete(PresetViewModel preset)
    {
        var index = Presets.IndexOf(preset);
        var wasActive = Settings.ActiveId == preset.Id;
        if (!store.Delete(preset.Model))
        {
            Notify(Loc.F("presetKept", preset.Model.Name));
            return;
        }
        Presets.Remove(preset);
        if (wasActive) SetActive(Settings.SyncTaskbar ? null : (ScheduledNow() ?? Presets.FirstOrDefault())?.Id);
        deleted = (preset, index, wasActive, Settings.ActiveId);
        OnPropertyChanged(nameof(CanUndoDelete));
        Status = Loc.F("presetDeleted", preset.Model.Name);
    }

    [RelayCommand]
    void UndoDelete()
    {
        if (deleted is not { } gone) return;
        deleted = null;
        OnPropertyChanged(nameof(CanUndoDelete));
        Presets.Insert(Math.Min(gone.Index, Presets.Count), gone.Preset);
        store.Save(gone.Preset.Model);
        RefreshNext(DateTime.Now);
        if (gone.Active && Settings.ActiveId == gone.Fallback) SetActive(gone.Preset.Id);
        Status = Loc.F("presetRestored", gone.Preset.Model.Name);
    }

    public void ForgetDeleted()
    {
        if (deleted is null) return;
        deleted = null;
        OnPropertyChanged(nameof(CanUndoDelete));
        Status = "";
    }

    public void Evaluate() => Tick(DateTime.Now);

    void Tick(DateTime now)
    {
        var minute = now.Ticks / TimeSpan.TicksPerMinute;
        if (minute != lastMinute)
        {
            lastMinute = minute;
            RefreshNext(now);
        }

        var models = Presets.Select(p => p.Model).ToList();
        triggers.Observe(now, models, OpenWindows().Where(w => w.Exe is not null).Select(w => Path.GetFileName(w.Exe!)));
        if (IsBusy) return;
        var scheduled = ScheduleResolver.At(models, now);
        if (Settings.AutoSwitch)
        {
            if (triggers.Engage(models, Settings.ActiveId, CanApplyModel) is { } won)
            {
                scheduleStarted = true;
                lastScheduledId = scheduled?.Id;
                _ = ApplyAsync(Presets.First(p => p.Model == won), auto: true);
                return;
            }
            if (triggers.Release(models, scheduled, Settings.ActiveId, CanApplyModel) is { } back)
            {
                _ = ApplyAsync(Presets.First(p => p.Model == back), auto: true);
                return;
            }
            if (triggers.Holds(models, CanApplyModel))
            {
                scheduleStarted = true;
                lastScheduledId = scheduled?.Id;
                return;
            }
        }
        else triggers.Forget();
        if (scheduleStarted && scheduled?.Id == lastScheduledId) return;
        scheduleStarted = true;
        lastScheduledId = scheduled?.Id;
        if (!Settings.AutoSwitch || scheduled is null) return;
        var target = Presets.First(p => p.Model == scheduled);
        if (target.Id != Settings.ActiveId && CanApply(target)) _ = ApplyAsync(target, auto: true);
    }

    public void SetLanguage(string code)
    {
        Loc.Instance.Set(code);
        Settings.Language = Loc.Instance.Language;
        Settings.Save();
        Always.RefreshText();
        foreach (var p in Presets) p.RefreshText();
        RefreshCopies();
        RefreshNext(DateTime.Now);
        Status = "";
    }

    void RefreshNext(DateTime now)
    {
        var next = ScheduleResolver.Next(Presets.Select(p => p.Model).ToList(), now);
        NextText = next is { } n
            ? Loc.F("nextSwitch", n.At.ToString("ddd HH:mm", Loc.Instance.Culture).TrimEnd('.'), n.To?.Name ?? Loc.T("free"))
            : Loc.T("noSchedule");
    }
}

