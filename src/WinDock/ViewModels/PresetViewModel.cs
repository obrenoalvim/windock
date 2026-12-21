using System.Collections.ObjectModel;
using System.Globalization;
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

public sealed partial class WidgetChoice(string kind, bool isOn, Action<WidgetChoice> toggled, Func<string, WidgetSpec?> spec, Action resized)
    : ObservableObject
{
    public string Kind { get; } = kind;
    public string Label => Loc.T("widget_" + Kind);

    [ObservableProperty] bool isOn = isOn;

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
            if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number))
            {
                OnPropertyChanged();
                return;
            }
            var clamped = Math.Clamp(number, option.Min, option.Max);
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

    public void RefreshText() => OnPropertyChanged(nameof(Title));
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
        Pins = new ObservableCollection<PinViewModel>(model.Items.Select(WrapPin));
        var shown = model.ShownWidgets.Select(w => w.Kind).ToHashSet();
        Widgets = new ObservableCollection<WidgetChoice>(WidgetSpec.Kinds.Select(k =>
            new WidgetChoice(k, shown.Contains(k), ToggleWidget, FindWidget, () => changed(this))));
        WidgetGroups = WidgetSpec.Groups
            .Append((Key: "other", Kinds: WidgetSpec.Kinds.Except(WidgetSpec.Groups.SelectMany(g => g.Kinds)).ToArray()))
            .Select(g => new WidgetGroup(g.Key, Widgets.Where(w => g.Kinds.Contains(w.Kind)).ToList()))
            .Where(g => g.Items.Count > 0)
            .ToList();
        AddSlotCommand = new RelayCommand(AddSlot);
    }

    public Preset Model { get; }
    public int Index { get; }
    public string Id => Model.Id;
    public string Glyph => Model.Glyph;
    public SolidColorBrush Accent { get; }
    public ObservableCollection<SlotViewModel> Slots { get; }
    public ObservableCollection<PinViewModel> Pins { get; }
    public ObservableCollection<WidgetChoice> Widgets { get; }
    public IReadOnlyList<WidgetGroup> WidgetGroups { get; }
    public ICommand AddSlotCommand { get; }
    public bool HasItems => Model.Items.Count > 0;
    public string Count => Model.Items.Count == 1 ? Loc.T("countOne") : Loc.F("countMany", Model.Items.Count);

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
        Model.Widgets = current.Where(s => on.Contains(s.Kind))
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

    public void RefreshText()
    {
        OnPropertyChanged(nameof(Count));
        foreach (var pin in Pins) pin.RefreshText();
        foreach (var slot in Slots) slot.RefreshText();
        foreach (var widget in Widgets) widget.RefreshText();
        foreach (var group in WidgetGroups) group.RefreshText();
    }

    public void RemoveDuplicates()
    {
        var seen = new HashSet<string>();
        var duplicates = Pins.Where(p => !PinBuilder.TryAdd(seen, p.Model)).ToList();
        foreach (var d in duplicates)
        {
            Model.Items.Remove(d.Model);
            Pins.Remove(d);
        }
        if (duplicates.Count > 0) ItemsChanged();
    }

    PinViewModel WrapPin(PinItem item) => new(item, RemovePin, MovePin);

    void RemovePin(PinViewModel pin)
    {
        Model.Items.Remove(pin.Model);
        Pins.Remove(pin);
        ItemsChanged();
    }

    void MovePin(PinViewModel pin, int delta)
    {
        var from = Pins.IndexOf(pin);
        var to = from + delta;
        if (from < 0 || to < 0 || to >= Pins.Count) return;
        Pins.Move(from, to);
        Model.Items.RemoveAt(from);
        Model.Items.Insert(to, pin.Model);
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
}
