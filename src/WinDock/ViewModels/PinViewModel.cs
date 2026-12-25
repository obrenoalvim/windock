using System.Windows.Input;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinDock.Models;
using WinDock.Services;

namespace WinDock.ViewModels;

public sealed partial class PinViewModel : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    public const int MaxNameLength = 60;

    readonly Action<PinViewModel> changed;
    Lazy<ImageSource?> icon;

    public PinViewModel(PinItem model, Action<PinViewModel> remove, Action<PinViewModel, int> move, Action<PinViewModel> changed)
    {
        Model = model;
        this.changed = changed;
        icon = Fresh();
        RemoveCommand = new RelayCommand(() => remove(this));
        MoveLeftCommand = new RelayCommand(() => move(this, -1));
        MoveRightCommand = new RelayCommand(() => move(this, 1));
        GroupWithNextCommand = new RelayCommand(() => Join?.Invoke(this));
        UngroupCommand = new RelayCommand(() => Split?.Invoke(this));
    }

    public Action<PinViewModel>? Join { get; init; }
    public Action<PinViewModel>? Split { get; init; }

    int place;
    int total;

    public void RefreshText()
    {
        OnPropertyChanged(nameof(Tip));
        OnPropertyChanged(nameof(AutomationName));
    }

    public void SetPlace(int at, int count)
    {
        place = at + 1;
        total = count;
        OnPropertyChanged(nameof(AutomationName));
    }

    public string AutomationName => $"{Tip}, {Loc.F("pinPlace", place, total)}";

    public PinItem Model { get; }
    public string Name => Model.Name;
    public ImageSource? Icon => icon.Value;
    public bool HasIcon => Icon is not null;
    public bool CanEdit => !Model.Separator;
    public bool IsGroup => Model.Group is not null;
    public bool CanChangeIcon => CanEdit && !IsGroup;
    public bool CanRestoreIcon => CanChangeIcon && Model.CustomIcon is not null;
    [ObservableProperty] bool canGroupWithNext;
    public string Initial => Name.Length > 0 ? Name[..1].ToUpperInvariant() : "?";
    [ObservableProperty] bool dragging;
    [ObservableProperty] bool dropTarget;
    [ObservableProperty] bool editing;

    partial void OnDraggingChanged(bool value) => OnPropertyChanged(nameof(Fade));

    public bool IsSeparator => Model.Separator;
    public double Fade => (Model.Separator || Model.Exists ? 1 : 0.35) * (Dragging ? 0.4 : 1);
    public string Tip => Model.Separator ? Loc.T("separator")
        : Model.Group is { } members ? $"{Model.Name}: {string.Join(", ", members.Select(m => m.Name))}"
        : Model.Exists ? Model.Name : Loc.F("notFound", Model.Name);
    public ICommand GroupWithNextCommand { get; }
    public ICommand UngroupCommand { get; }
    public ICommand RemoveCommand { get; }
    public ICommand MoveLeftCommand { get; }
    public ICommand MoveRightCommand { get; }

    public void BeginRename() => Editing = true;

    public void CancelRename() => Editing = false;

    public void Rename(string text)
    {
        Editing = false;
        var clean = text.Trim();
        if (clean.Length == 0 || clean == Model.Name) return;
        Model.Name = clean.Length > MaxNameLength ? clean[..MaxNameLength] : clean;
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Initial));
        RefreshText();
        changed(this);
    }

    public bool TrySetIcon(string path)
    {
        var stored = IconFiles.Custom(path);
        if (stored is null) return false;
        Model.CustomIcon = stored;
        ReloadIcon();
        changed(this);
        return true;
    }

    public void RestoreIcon()
    {
        Model.CustomIcon = null;
        ReloadIcon();
        changed(this);
    }

    Lazy<ImageSource?> Fresh() => new(() => Model.Separator || IsGroup ? null : ShellIcons.ForPin(Model));

    void ReloadIcon()
    {
        icon = Fresh();
        OnPropertyChanged(nameof(Icon));
        OnPropertyChanged(nameof(HasIcon));
        OnPropertyChanged(nameof(CanRestoreIcon));
    }
}
