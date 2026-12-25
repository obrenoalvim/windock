using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using System.Windows.Input;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinDock.Models;
using WinDock.Services;

namespace WinDock.ViewModels;

public sealed record SizeOption(string Value, string Label)
{
    public override string ToString() => Label;
}

public sealed record SoundOption(string Id, string Name, string Label)
{
    public override string ToString() => Label;
}

public sealed partial class WidgetChoice(string kind, bool isOn, Action<WidgetChoice> toggled, Func<string, WidgetSpec?> spec, Action resized)
    : ObservableObject
{
    public string Kind { get; } = kind;
    public string Label => Loc.T("widget_" + Kind);
    public string Description => Loc.T("widgetDesc_" + Kind);

    [ObservableProperty] bool isOn = isOn;
    [ObservableProperty] bool visible = true;

    partial void OnIsOnChanged(bool value)
    {
        toggled(this);
        OnPropertyChanged(nameof(Size));
        OnPropertyChanged(nameof(ShowsSize));
    }

    public bool ShowsSize => IsOn && !WidgetSpec.SingleSize.Contains(Kind);

    public IReadOnlyList<SizeOption> Sizes =>
        (Kind == WidgetSpec.Music
            ? new[] { "", WidgetSpec.SquareSize, WidgetSpec.WideSize, WidgetSpec.FullSize, WidgetSpec.BackdropSize }
            : new[] { "", WidgetSpec.SquareSize, WidgetSpec.WideSize })
        .Select(v => new SizeOption(v, Loc.T(SizeKey(v)))).ToList();

    string SizeKey(string size) => size switch
    {
        "" => "sizeDefault",
        WidgetSpec.SquareSize => "widgetSquare",
        WidgetSpec.WideSize => Kind == WidgetSpec.Music ? "musicPause" : "widgetWide",
        WidgetSpec.FullSize => "musicFull",
        _ => "musicBackdrop"
    };

    public string Size
    {
        get => spec(Kind)?.Size ?? "";
        set
        {
            if (spec(Kind) is not { } s || (s.Size ?? "") == value) return;
            s.Size = value.Length == 0 ? null : value;
            OnPropertyChanged();
            resized();
        }
    }

    public void RefreshText()
    {
        OnPropertyChanged(nameof(Label));
        OnPropertyChanged(nameof(Description));
        OnPropertyChanged(nameof(Sizes));
        OnPropertyChanged(nameof(Size));
    }
}

public sealed class OptionRow(WidgetOption option, WidgetSpec spec, Action changed) : ObservableObject
{
    string Prefix => $"opt_{option.Kind}_{option.Key}";

    public string Name => Loc.T(Prefix);
    public string Hint => Loc.T(Prefix + "_hint");
    public string Unit => option.Unit.Length == 0 ? "" : Loc.T(option.Unit);
    public bool IsChoice => option.Choices is not null;
    public bool IsNumber => !IsChoice;

    public IReadOnlyList<SizeOption> Choices =>
        [.. (option.Choices ?? []).Select((key, i) => new SizeOption(i.ToString(CultureInfo.InvariantCulture), Loc.T(key)))];

    public string Value
    {
        get => ((int)Math.Clamp(spec.Get(option.Key, option.Default), option.Min, option.Max)).ToString(CultureInfo.InvariantCulture);
        set
        {
            if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) || double.IsNaN(number))
            {
                OnPropertyChanged();
                return;
            }
            var clamped = Math.Round(Math.Clamp(number, option.Min, option.Max));
            spec.Set(option.Key, clamped == option.Default ? null : clamped);
            OnPropertyChanged();
            changed();
        }
    }
}

public sealed class WidgetGroup(string key, IReadOnlyList<WidgetChoice> items) : ObservableObject
{
    public IReadOnlyList<WidgetChoice> Items => items;
    public string Title => Loc.T("widgetGroup_" + key).ToUpperInvariant();
    public bool Visible => items.Any(w => w.Visible);

    public void RefreshText() => OnPropertyChanged(nameof(Title));

    public void RefreshVisible() => OnPropertyChanged(nameof(Visible));
}

public sealed partial class PresetViewModel : ObservableObject
{
    readonly Action<PresetViewModel> changed;

    public PresetViewModel(Preset model, int index, Action<PresetViewModel> changed)
    {
        Model = model;
        Index = index;
        this.changed = changed;
        Accent = new SolidColorBrush((Color)ColorConverter.ConvertFromString(model.Accent));
        Accent.Freeze();
        Slots = new ObservableCollection<SlotViewModel>(model.Schedule.Select(Wrap));
        Triggers = new ObservableCollection<TriggerChip>((model.Triggers ?? []).Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => new TriggerChip(n, RemoveTrigger)));
        Pins = new ObservableCollection<PinViewModel>(model.Items.Select(WrapPin));
        Pins.CollectionChanged += (_, _) => NumberPins();
        NumberPins();
        var shown = model.ShownWidgets.Select(w => w.Kind).ToHashSet();
        Widgets = new ObservableCollection<WidgetChoice>(WidgetSpec.Kinds.Select(k =>
            new WidgetChoice(k, shown.Contains(k), ToggleWidget, FindWidget, () => changed(this))));
        WidgetGroups = WidgetSpec.Groups
            .Append((Key: "other", Kinds: WidgetSpec.Kinds.Except(WidgetSpec.Groups.SelectMany(g => g.Kinds)).ToArray()))
            .Select(g => new WidgetGroup(g.Key, Widgets.Where(w => g.Kinds.Contains(w.Kind)).ToList()))
            .Where(g => g.Items.Count > 0)
            .ToList();
        AddSlotCommand = new RelayCommand(AddSlot);
        AddSeparatorCommand = new RelayCommand(() => AddItems([new PinItem { Separator = true }]));
    }

    public Preset Model { get; }
    public int Index { get; }
    public string Id => Model.Id;
    public string Glyph => Model.Glyph;
    public SolidColorBrush Accent { get; }
    public ObservableCollection<SlotViewModel> Slots { get; }
    public ObservableCollection<TriggerChip> Triggers { get; }
    public ObservableCollection<PinViewModel> Pins { get; }
    public ObservableCollection<WidgetChoice> Widgets { get; }
    public IReadOnlyList<WidgetGroup> WidgetGroups { get; }
    public ICommand AddSlotCommand { get; }
    public ICommand AddSeparatorCommand { get; }
    public bool HasItems => Model.Items.Any(i => !i.Separator);
    public string Count
    {
        get
        {
            var programs = PinGroups.Flatten(Model.Items).Count(i => !i.Separator);
            return programs == 1 ? Loc.T("countOne") : Loc.F("countMany", programs);
        }
    }

    WidgetSpec? CountdownSpec => Model.Widgets?.FirstOrDefault(w => w.Kind == WidgetSpec.Countdown);

    public bool HasCountdown => CountdownSpec is not null;

    public string CountdownDate
    {
        get => CountdownSpec?.Date ?? "";
        set
        {
            if (CountdownSpec is not { } spec) return;
            spec.Date = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
            OnPropertyChanged();
            changed(this);
        }
    }

    public string CountdownLabel
    {
        get => CountdownSpec?.Label ?? "";
        set
        {
            if (CountdownSpec is not { } spec) return;
            spec.Label = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
            OnPropertyChanged();
            changed(this);
        }
    }

    WidgetSpec? WeatherSpec => Model.Widgets?.FirstOrDefault(w => w.Kind == WidgetSpec.Weather);

    public bool HasWeather => WeatherSpec is not null;

    public string WeatherCity
    {
        get => WeatherSpec?.Label ?? "";
        set
        {
            if (WeatherSpec is not { } spec) return;
            spec.Label = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
            OnPropertyChanged();
            changed(this);
        }
    }

    WidgetSpec? FindWidget(string kind) => (Model.Widgets ??= Model.ShownWidgets.ToList()).FirstOrDefault(w => w.Kind == kind);

    void ToggleWidget(WidgetChoice choice)
    {
        var current = Model.ShownWidgets;
        var on = Widgets.Where(w => w.IsOn).Select(w => w.Kind).ToList();
        Model.Widgets = current.Where(s => on.Contains(s.Kind) || !WidgetSpec.Kinds.Contains(s.Kind))
            .Concat(on.Where(k => current.All(s => s.Kind != k)).Select(k => new WidgetSpec { Kind = k }))
            .ToList();
        OnPropertyChanged(nameof(HasCountdown));
        OnPropertyChanged(nameof(CountdownDate));
        OnPropertyChanged(nameof(CountdownLabel));
        OnPropertyChanged(nameof(HasWeather));
        OnPropertyChanged(nameof(WeatherCity));
        changed(this);
    }

    public string Name
    {
        get => Model.Name;
        set
        {
            if (string.IsNullOrWhiteSpace(value)) { OnPropertyChanged(); return; }
            Model.Name = value.Trim();
            OnPropertyChanged();
            changed(this);
        }
    }

    [ObservableProperty] bool isActive;

    [ObservableProperty] string widgetQuery = "";

    public bool NoWidgetQuery => WidgetQuery.Length == 0;
    public bool NoWidgetFound => WidgetQuery.Trim().Length > 0 && WidgetGroups.All(g => !g.Visible);

    partial void OnWidgetQueryChanged(string value) => FilterWidgets();

    void FilterWidgets()
    {
        foreach (var widget in Widgets) widget.Visible = Matches(WidgetQuery, widget.Label, widget.Description);
        foreach (var group in WidgetGroups) group.RefreshVisible();
        OnPropertyChanged(nameof(NoWidgetQuery));
        OnPropertyChanged(nameof(NoWidgetFound));
    }

    public static bool Matches(string query, params string[] texts)
    {
        var needle = Fold(query.Trim());
        return needle.Length == 0 || texts.Any(t => Fold(t).Contains(needle));
    }

    static string Fold(string text) => new string(text.Normalize(NormalizationForm.FormD)
        .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
        .ToArray()).ToLowerInvariant();

    public void AddItems(IEnumerable<PinItem> items)
    {
        foreach (var item in items)
        {
            Model.Items.Add(item);
            Pins.Add(WrapPin(item));
        }
        ItemsChanged();
    }

    public void InsertItem(PinItem item, int at)
    {
        at = Math.Clamp(at, 0, Pins.Count);
        Model.Items.Insert(at, item);
        Pins.Insert(at, WrapPin(item));
        ItemsChanged();
    }

    public void Place(PinItem item, PinItem? before, bool atStart)
    {
        var from = Model.Items.IndexOf(item);
        if (from < 0 || ReferenceEquals(item, before)) return;
        var pin = Pins[from];
        Model.Items.RemoveAt(from);
        Pins.RemoveAt(from);
        var to = before is not null && Model.Items.IndexOf(before) is >= 0 and var i ? i : atStart ? 0 : Model.Items.Count;
        Model.Items.Insert(to, item);
        Pins.Insert(to, pin);
        if (to != from) ItemsChanged();
    }

    public void ReplaceItems(IEnumerable<PinItem> items)
    {
        Model.Items.Clear();
        Pins.Clear();
        AddItems(items);
    }

    public bool HasPlaces => Model.Places is { Count: > 0 };
    public string PlacesText => Loc.F("placeCount", Model.Places?.Count ?? 0);

    public bool PlaceOnEnter
    {
        get => Model.PlaceOnEnter;
        set
        {
            Model.PlaceOnEnter = value;
            OnPropertyChanged();
            changed(this);
        }
    }

    public void RefreshPlaces()
    {
        OnPropertyChanged(nameof(HasPlaces));
        OnPropertyChanged(nameof(PlacesText));
    }

    public string? WallpaperPath
    {
        get => Model.Wallpaper;
        set
        {
            Model.Wallpaper = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasWallpaper));
            OnPropertyChanged(nameof(WallpaperThumb));
            changed(this);
        }
    }

    public bool HasWallpaper => Model.Wallpaper is not null;

    public ImageSource? WallpaperThumb => Model.Wallpaper is { } path ? Photos.Load(path) : null;

    public IReadOnlyList<SoundOption> OutputOptions { get; private set; } = [];

    public string OutputId
    {
        get => Model.Output?.Id ?? "";
        set
        {
            if (value is null || value == OutputId) return;
            Model.Output = value.Length == 0 ? null : new SoundOutput { Id = value, Name = OutputOptions.FirstOrDefault(o => o.Id == value)?.Name ?? value };
            OnPropertyChanged();
            changed(this);
        }
    }

    IReadOnlyList<AudioDevice>? shownOutputs;

    public void ShowOutputs(IReadOnlyList<AudioDevice> outputs)
    {
        shownOutputs = outputs;
        var devices = outputs.Select(d => new SoundOption(d.Id, d.Name, d.Name)).ToList();
        if (Model.Output is { Id: { Length: > 0 } id } saved && devices.All(d => d.Id != id))
        {
            var name = saved.Name ?? id;
            devices.Add(new SoundOption(id, name, Loc.F("lookOffTag", name)));
        }
        OutputOptions = [new SoundOption("", "", Loc.T("lookKeepOutput")), .. devices];
        OnPropertyChanged(nameof(OutputOptions));
        OnPropertyChanged(nameof(OutputId));
    }

    public void RefreshText()
    {
        RefreshPlaces();
        if (shownOutputs is not null) ShowOutputs(shownOutputs);
        OnPropertyChanged(nameof(Count));
        foreach (var pin in Pins) pin.RefreshText();
        foreach (var slot in Slots) slot.RefreshText();
        foreach (var widget in Widgets) widget.RefreshText();
        foreach (var group in WidgetGroups) group.RefreshText();
        FilterWidgets();
    }

    public void RemoveDuplicates()
    {
        var seen = new HashSet<string>();
        var kept = new List<PinItem>();
        var removed = false;
        foreach (var item in Model.Items)
        {
            if (item.Group is { } members)
            {
                var unique = members.Where(m => PinBuilder.TryAdd(seen, m)).ToList();
                removed |= unique.Count < members.Count;
                item.Group = unique;
                kept.Add(item);
            }
            else if (PinBuilder.TryAdd(seen, item)) kept.Add(item);
            else removed = true;
        }
        if (removed) ReplaceItems(PinGroups.Clean(kept));
    }

    public void GroupWithNext(PinViewModel pin)
    {
        var at = Model.Items.IndexOf(pin.Model);
        if (PinGroups.CanJoin(Model.Items, at)) ReplaceItems(PinGroups.Join(Model.Items, at));
    }

    public void Ungroup(PinViewModel pin)
    {
        if (PinGroups.Ungroup(Model.Items, pin.Model) is { } next) ReplaceItems(next);
    }

    PinViewModel WrapPin(PinItem item) => new(item, RemovePin, MovePin, _ => ItemsChanged()) { Join = GroupWithNext, Split = Ungroup };

    void RemovePin(PinViewModel pin)
    {
        Model.Items.Remove(pin.Model);
        Pins.Remove(pin);
        ItemsChanged();
    }

    public Action Detach(PinViewModel pin)
    {
        var at = Pins.IndexOf(pin);
        var after = at + 1 < Pins.Count ? Pins[at + 1].Model : null;
        RemovePin(pin);
        return () => Reinsert(pin.Model, after, at);
    }

    void Reinsert(PinItem item, PinItem? after, int at)
    {
        var to = after is null ? at : Model.Items.IndexOf(after);
        InsertItem(item, to < 0 ? at : to);
    }

    public PinViewModel? PinOf(PinItem item) => Pins.FirstOrDefault(p => ReferenceEquals(p.Model, item));

    void MovePin(PinViewModel pin, int delta) => DropPin(pin, Pins.IndexOf(pin) + delta);

    void NumberPins()
    {
        var items = Pins.Select(p => p.Model).ToList();
        for (var i = 0; i < Pins.Count; i++)
        {
            Pins[i].SetPlace(i, Pins.Count);
            Pins[i].CanGroupWithNext = PinGroups.CanJoin(items, i);
        }
    }

    public static int Neighbor(int index, int delta, int count)
    {
        var to = index + delta;
        return index >= 0 && index < count && to >= 0 && to < count ? to : -1;
    }

    public static int FocusAfterRemove(int index, int count) => count < 2 ? -1 : Math.Min(index, count - 2);

    public static int MovedIndex(int from, int to, int count)
    {
        if (from < 0 || from >= count || to < 0 || to > count) return -1;
        var target = Math.Min(to, count - 1);
        return target == from ? -1 : target;
    }

    public void DropPin(PinViewModel pin, int to)
    {
        var from = Pins.IndexOf(pin);
        var at = MovedIndex(from, to, Pins.Count);
        if (at < 0) return;
        Pins.Move(from, at);
        Model.Items.RemoveAt(from);
        Model.Items.Insert(at, pin.Model);
        ItemsChanged();
    }

    void ItemsChanged()
    {
        OnPropertyChanged(nameof(HasItems));
        OnPropertyChanged(nameof(Count));
        changed(this);
    }

    SlotViewModel Wrap(Slot slot) =>
        new(slot, Accent, () => changed(this), RemoveSlot);

    void AddSlot()
    {
        var slot = new Slot { Days = "Mon-Fri", Start = "09:00", End = "18:00" };
        Model.Schedule.Add(slot);
        Slots.Add(Wrap(slot));
        changed(this);
    }

    void RemoveSlot(SlotViewModel slot)
    {
        Model.Schedule.Remove(slot.Model);
        Slots.Remove(slot);
        changed(this);
    }

    public bool AddTrigger(string exe)
    {
        Model.Triggers ??= [];
        if (Model.Triggers.Count >= ProgramTrigger.Max || Model.Triggers.Contains(exe, StringComparer.OrdinalIgnoreCase)) return false;
        Model.Triggers.Add(exe);
        Triggers.Add(new TriggerChip(exe, RemoveTrigger));
        changed(this);
        return true;
    }

    void RemoveTrigger(TriggerChip chip)
    {
        Model.Triggers?.RemoveAll(n => n.Equals(chip.Name, StringComparison.OrdinalIgnoreCase));
        Triggers.Remove(chip);
        changed(this);
    }
}

public sealed class TriggerChip
{
    public TriggerChip(string name, Action<TriggerChip> remove)
    {
        Name = name;
        RemoveCommand = new RelayCommand(() => remove(this));
    }

    public string Name { get; }
    public ICommand RemoveCommand { get; }
}
