using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Views;

public partial class ConfigWindow : Window
{
    readonly MainViewModel vm;
    readonly System.Windows.Threading.DispatcherTimer usageTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    readonly SelfUsage usage = new();

    public ConfigWindow(MainViewModel vm)
    {
        this.vm = vm;
        InitializeComponent();
        DataContext = vm;
        vm.PickSavePath = PickSavePath;
        vm.PickOpenPath = PickOpenPath;
        vm.ConfirmImport = ConfirmImport;
        vm.Dock.PropertyChanged += OnDockProperty;
        MaxHeight = SystemParameters.WorkArea.Height;

        KeyDown += (_, e) => { if (e.Key == Key.Escape) Hide(); };
        usageTimer.Tick += (_, _) => ShowUsage();
        IsVisibleChanged += (_, _) =>
        {
            if (!IsVisible)
            {
                usageTimer.Stop();
                vm.ForgetDeleted();
                return;
            }
            ShowUsage();
            usageTimer.Start();
            vm.RefreshOutputs();
        };
        Loc.Instance.PropertyChanged += (_, _) => ShowLanguage();
        ShowLanguage();
    }

    void OnWidgetSearchChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is TextBox { Tag: FrameworkElement area } box)
            area.MinHeight = box.Text.Length == 0 ? 0 : Math.Max(area.MinHeight, area.ActualHeight);
    }

    void OnWidgetSearchKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || sender is not TextBox { Text.Length: > 0 } box) return;
        box.Text = "";
        e.Handled = true;
    }

    public void Toggle()
    {
        if (IsVisible) Hide();
        else Open();
    }

    public void Open()
    {
        FillScreens();
        vm.RefreshCopies();
        Show();
        Topmost = true;
        Activate();
        Topmost = false;
    }

    void OnEnvironmentsTab(object sender, RoutedEventArgs e) => ShowTab(dock: false);

    void OnDockTab(object sender, RoutedEventArgs e) => ShowTab(dock: true);

    void ShowTab(bool dock)
    {
        EnvTab.IsChecked = !dock;
        DockTab.IsChecked = dock;
        EnvironmentsPage.Visibility = dock ? Visibility.Collapsed : Visibility.Visible;
        DockPage.Visibility = dock ? Visibility.Visible : Visibility.Collapsed;
    }

    public sealed record ThemeChoice(string Id, string Name, System.Windows.Media.Brush Swatch, System.Windows.Media.Brush Rim);

    bool fillingThemes;

    void FillThemes()
    {
        fillingThemes = true;
        ThemeBox.ItemsSource = WinDock.Models.DockTheme.Choices(vm.Dock.Custom).Select(t => new ThemeChoice(
            t.Id,
            Loc.T("theme" + char.ToUpperInvariant(t.Id[0]) + t.Id[1..]),
            new System.Windows.Media.LinearGradientBrush(Color(t.BarTop), Color(t.BarBottom), 90),
            new System.Windows.Media.SolidColorBrush(Color(t.Stroke ?? "#59FFFFFF")))).ToList();
        ThemeBox.SelectedValue = vm.Dock.Theme;
        fillingThemes = false;
        ShowCustom();
        FillIconStyles();
        FillWidgetLooks();
    }

    bool refreshingThemes;

    void OnDockProperty(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(DockOptions.Theme) || refreshingThemes) return;
        refreshingThemes = true;
        Dispatcher.BeginInvoke(RefreshThemes, System.Windows.Threading.DispatcherPriority.Background);
    }

    void RefreshThemes()
    {
        refreshingThemes = false;
        var custom = WinDock.Models.DockTheme.FromCustom(vm.Dock.Custom);
        if (ThemeBox.Items.OfType<ThemeChoice>().FirstOrDefault(c => c.Id == custom.Id) is { Swatch: System.Windows.Media.LinearGradientBrush swatch, Rim: System.Windows.Media.SolidColorBrush rim })
        {
            swatch.GradientStops[0].Color = Color(custom.BarTop);
            swatch.GradientStops[1].Color = Color(custom.BarBottom);
            rim.Color = Color(custom.Stroke ?? "#59FFFFFF");
        }
        fillingThemes = true;
        ThemeBox.SelectedValue = vm.Dock.Theme;
        fillingThemes = false;
        ShowCustom();
        FillIconStyles();
        FillWidgetLooks();
    }

    void ShowCustom() =>
        CustomPanel.Visibility = vm.Dock.Theme == WinDock.Models.DockTheme.CustomId ? Visibility.Visible : Visibility.Collapsed;

    void OnThemePicked(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (fillingThemes || ThemeBox.SelectedValue is not string id || id == vm.Dock.Theme) return;
        vm.Dock.Theme = id;
    }

    public sealed record IconStyleChoice(string Id, string Name, IReadOnlyList<System.Windows.Media.ImageSource> Previews);

    bool fillingStyles;

    void FillIconStyles()
    {
        fillingStyles = true;
        var theme = WinDock.Models.DockTheme.Find(vm.Dock.Theme, vm.Dock.Custom);
        var accent = vm.Active?.Model.Accent ?? "#FFB547";
        var samples = PinGroups.Flatten(vm.Always.Model.Items.Concat(vm.Active?.Model.Items ?? []))
            .Where(p => !p.Separator).Select(p => ShellIcons.ForPin(p, 128)).OfType<System.Windows.Media.ImageSource>().Distinct().Take(4).ToList();
        if (samples.Count == 0 && ShellIcons.ForPath(Environment.ProcessPath ?? "", 128) is { } own) samples.Add(own);
        IconStyleBox.ItemsSource = IconStyles.All.Select(s => new IconStyleChoice(
            s,
            Loc.T("iconStyle_" + s),
            samples.Select(i => IconStyles.Apply(i, s, theme, accent)).OfType<System.Windows.Media.ImageSource>().ToList())).ToList();
        IconStyleBox.SelectedValue = vm.Dock.IconStyle;
        fillingStyles = false;
    }

    void OnIconStylePicked(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!fillingStyles && IconStyleBox.SelectedValue is string id && id != vm.Dock.IconStyle) vm.Dock.IconStyle = id;
    }

    public sealed record LookSample(System.Windows.Media.Brush Surface, System.Windows.Media.Brush Ink, System.Windows.Media.Brush Border);

    public sealed record WidgetLookChoice(string Id, string Name, IReadOnlyList<LookSample> Samples);

    bool fillingLooks;

    static LookSample Sample(WidgetPalette p) => new(
        new System.Windows.Media.LinearGradientBrush(p.Top, p.Bottom, 45),
        new System.Windows.Media.SolidColorBrush(p.Ink),
        new System.Windows.Media.SolidColorBrush(p.Border));

    void FillWidgetLooks()
    {
        fillingLooks = true;
        var theme = WinDock.Models.DockTheme.Find(vm.Dock.Theme, vm.Dock.Custom);
        var accent = Color(vm.Active?.Model.Accent ?? "#FFB547");
        WidgetLookBox.ItemsSource = WidgetLooks.All.Select(l => new WidgetLookChoice(l, Loc.T("widgetLook_" + l), WidgetLooks.Samples(l, theme, accent).Select(Sample).ToList())).ToList();
        WidgetLookBox.SelectedValue = vm.Dock.WidgetLook;
        fillingLooks = false;
    }

    void OnWidgetLookPicked(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!fillingLooks && WidgetLookBox.SelectedValue is string id && id != vm.Dock.WidgetLook) vm.Dock.WidgetLook = id;
    }

    void OnCopyTheme(object sender, RoutedEventArgs e) =>
        vm.Notify(CustomThemeShare.Copy(vm.Dock.Custom) ? Loc.T("customCopied") : Loc.T("clipboardBusy"));

    void OnPasteTheme(object sender, RoutedEventArgs e)
    {
        if (CustomThemeShare.PasteFromClipboard() is not { } theme)
        {
            vm.Notify(Loc.T("customInvalid"));
            return;
        }
        vm.Dock.PasteCustom(theme);
        vm.Notify(Loc.T("customPasted"));
    }

    void OnResetTheme(object sender, RoutedEventArgs e) => vm.Dock.ResetCustom();

    static System.Windows.Media.Color Color(string hex) => (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex);

    void FillScreens()
    {
        var screens = System.Windows.Forms.Screen.AllScreens;
        ScreenRow.Visibility = screens.Length > 1 ? Visibility.Visible : Visibility.Collapsed;
        Screens.Children.Clear();
        if (screens.Length < 2) return;
        AddScreenChip(Loc.T("allScreens"), vm.Dock.AllScreens, () => vm.Dock.AllScreens = true);
        var current = screens.FirstOrDefault(s => s.DeviceName == vm.Dock.Screen) ?? System.Windows.Forms.Screen.PrimaryScreen;
        for (var i = 0; i < screens.Length; i++)
        {
            var screen = screens[i];
            AddScreenChip($"{i + 1}  {screen.Bounds.Width}×{screen.Bounds.Height}", !vm.Dock.AllScreens && screen.DeviceName == current?.DeviceName, () =>
            {
                vm.Dock.Screen = screen.DeviceName;
                vm.Dock.AllScreens = false;
            });
        }
    }

    void AddScreenChip(string label, bool on, Action pick)
    {
        var chip = new System.Windows.Controls.Primitives.ToggleButton
        {
            Content = label,
            Style = (Style)FindResource("ChipToggle"),
            IsChecked = on
        };
        chip.Click += (_, _) =>
        {
            pick();
            FillScreens();
        };
        Screens.Children.Add(chip);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        e.Cancel = true;
        Hide();
    }

    void OnHeaderDrag(object sender, MouseButtonEventArgs e) => DragMove();

    const string PinFormat = "WinDock.PinDrag";

    sealed record PinDrag(PresetViewModel From, PinViewModel Pin);

    Point? pressAt;
    PinDrag? pressed;
    PinViewModel? marked;

    void OnPinPress(object sender, MouseButtonEventArgs e)
    {
        var list = (ItemsControl)sender;
        var container = ItemsControl.ContainerFromElement(list, (DependencyObject)e.OriginalSource);
        pressed = container is null or FrameworkElement { DataContext: PinViewModel { Editing: true } } ? null : new PinDrag((PresetViewModel)list.DataContext, (PinViewModel)((FrameworkElement)container).DataContext);
        pressAt = e.GetPosition(null);
    }

    void OnPinMove(object sender, MouseEventArgs e)
    {
        if (pressed is not { } drag || pressAt is not { } start || e.LeftButton != MouseButtonState.Pressed) return;
        var now = e.GetPosition(null);
        if (Math.Abs(now.X - start.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(now.Y - start.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        pressed = null;
        drag.Pin.Dragging = true;
        try
        {
            DragDrop.DoDragDrop((ItemsControl)sender, new DataObject(PinFormat, drag), DragDropEffects.Move);
        }
        finally
        {
            drag.Pin.Dragging = false;
            Mark(null);
        }
    }

    void OnPinDragOver(object sender, DragEventArgs e)
    {
        var list = (ItemsControl)sender;
        var drag = DragOf(list, e);
        var at = drag is null ? -1 : PresetViewModel.MovedIndex(drag.From.Pins.IndexOf(drag.Pin), SlotAt(list, e), list.Items.Count);
        e.Effects = at < 0 ? DragDropEffects.None : DragDropEffects.Move;
        Mark(at < 0 ? null : drag!.From.Pins[at]);
        e.Handled = true;
    }

    void OnPinDragLeave(object sender, DragEventArgs e) => Mark(null);

    void OnPinDrop(object sender, DragEventArgs e)
    {
        var list = (ItemsControl)sender;
        if (DragOf(list, e) is not { } drag) return;
        drag.From.DropPin(drag.Pin, SlotAt(list, e));
        Mark(null);
        e.Handled = true;
    }

    static PinDrag? DragOf(ItemsControl list, DragEventArgs e) =>
        e.Data.GetData(PinFormat) is PinDrag drag && ReferenceEquals(drag.From, list.DataContext) ? drag : null;

    static int SlotAt(ItemsControl list, DragEventArgs e)
    {
        if (ItemsControl.ContainerFromElement(list, (DependencyObject)e.OriginalSource) is { } container)
            return list.ItemContainerGenerator.IndexFromContainer(container);
        var last = (FrameworkElement)list.ItemContainerGenerator.ContainerFromIndex(list.Items.Count - 1);
        var at = e.GetPosition(last);
        return at.X >= last.ActualWidth && at.Y >= 0 ? list.Items.Count : -1;
    }

    protected override void OnPreviewMouseDown(MouseButtonEventArgs e)
    {
        pressed = null;
        base.OnPreviewMouseDown(e);
    }

    protected override void OnPreviewMouseUp(MouseButtonEventArgs e)
    {
        pressed = null;
        base.OnPreviewMouseUp(e);
    }

    void Mark(PinViewModel? pin)
    {
        if (ReferenceEquals(marked, pin)) return;
        if (marked is not null) marked.DropTarget = false;
        marked = pin;
        if (pin is not null) pin.DropTarget = true;
    }

    static PinViewModel? PinOf(object sender) => (sender as FrameworkElement)?.DataContext as PinViewModel;

    void OnRenamePin(object sender, RoutedEventArgs e) => PinOf(sender)?.BeginRename();

    void OnChangeIcon(object sender, RoutedEventArgs e)
    {
        if (PinOf(sender) is not { } pin) return;
        var dialog = new OpenFileDialog { Title = Loc.T("changeIcon"), Filter = Loc.T("iconFilter") };
        if (dialog.ShowDialog(this) != true) return;
        if (!pin.TrySetIcon(dialog.FileName)) vm.Notify(Loc.T("iconUnreadable"));
    }

    void OnRestoreIcon(object sender, RoutedEventArgs e) => PinOf(sender)?.RestoreIcon();

    void OnPinKey(object sender, KeyEventArgs e)
    {
        var list = (ItemsControl)sender;
        if (e.OriginalSource is not Label { DataContext: PinViewModel { Editing: false } pin } || list.DataContext is not PresetViewModel preset) return;
        var at = preset.Pins.IndexOf(pin);
        var moving = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        var delta = e.Key is Key.Left or Key.Up ? -1 : e.Key is Key.Right or Key.Down ? 1 : 0;
        if (delta != 0)
        {
            var to = PresetViewModel.Neighbor(at, delta, preset.Pins.Count);
            if (to >= 0)
            {
                if (moving) preset.DropPin(pin, to);
                FocusAt(list, moving ? preset.Pins.IndexOf(pin) : to);
            }
        }
        else if (e.Key == Key.Delete && !e.IsRepeat)
        {
            var next = PresetViewModel.FocusAfterRemove(at, preset.Pins.Count);
            pin.RemoveCommand.Execute(null);
            if (next >= 0) FocusAt(list, next);
            else FocusAddButton(list);
        }
        else return;
        e.Handled = true;
    }

    static void FocusAt(ItemsControl list, int at)
    {
        list.UpdateLayout();
        if (list.ItemContainerGenerator.ContainerFromIndex(at) is { } container && Descendant<Label>(container) is { } label) label.Focus();
    }

    static void FocusAddButton(ItemsControl list)
    {
        DependencyObject? card = list;
        while (card is not null and not Border) card = System.Windows.Media.VisualTreeHelper.GetParent(card);
        if (card is not null && Descendant<Button>(card, b => b.Tag is "pinAdd") is { } add) add.Focus();
    }

    static T? Descendant<T>(DependencyObject root, Func<T, bool>? match = null) where T : DependencyObject
    {
        for (var i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            if (child is T found && (match?.Invoke(found) ?? true)) return found;
            if (Descendant<T>(child, match) is { } deep) return deep;
        }
        return null;
    }

    void OnNameEditVisible(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is not TextBox { IsVisible: true } box || box.DataContext is not PinViewModel pin) return;
        box.Text = pin.Name;
        Dispatcher.BeginInvoke(() =>
        {
            box.Focus();
            box.SelectAll();
        }, System.Windows.Threading.DispatcherPriority.Input);
    }

    void OnNameEditKey(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox { DataContext: PinViewModel pin } box) return;
        if (e.Key == Key.Enter) pin.Rename(box.Text);
        else if (e.Key == Key.Escape) pin.CancelRename();
        else return;
        e.Handled = true;
    }

    void OnNameEditLost(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox { DataContext: PinViewModel pin }) pin.CancelRename();
    }

    void OnAddProgram(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not PresetViewModel preset) return;
        var picker = new ProgramPicker { Owner = this };
        if (picker.ShowDialog() == true) vm.AddPrograms(preset, picker.Chosen);
    }

    void OnAddTrigger(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not PresetViewModel preset) return;
        var picker = new ProgramPicker { Owner = this };
        if (picker.ShowDialog() == true) vm.AddTriggers(preset, picker.Chosen);
    }

    void OnSavePlaces(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is PresetViewModel preset) vm.SavePlaces(preset);
    }

    void OnForgetPlaces(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is PresetViewModel preset) vm.ForgetPlaces(preset);
    }

    void OnChooseWallpaper(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not PresetViewModel preset) return;
        var dialog = new OpenFileDialog { Title = Loc.T("lookWallpaper"), Filter = Loc.T("lookImageFilter") };
        if (dialog.ShowDialog(this) == true) vm.SetWallpaper(preset, dialog.FileName);
    }

    void OnUseCurrentWallpaper(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is PresetViewModel preset) vm.UseCurrentWallpaper(preset);
    }

    void OnClearWallpaper(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is PresetViewModel preset) vm.SetWallpaper(preset, null);
    }

    async void OnRestoreWallpaper(object sender, RoutedEventArgs e) => await vm.RestoreWallpaperAsync();

    void OnMore(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: PresetViewModel preset } button) return;
        var menu = new ContextMenu { PlacementTarget = button, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        if (preset.HasPlaces) menu.Items.Add(MenuEntry("placeNow", () => vm.ArrangeWindows(preset)));
        menu.Items.Add(MenuEntry("duplicate", () => vm.DuplicateCommand.Execute(preset)));
        menu.Items.Add(MenuEntry("export", () => vm.ExportCommand.Execute(preset)));
        menu.Items.Add(MenuEntry("delete", () => AskDelete(preset)));
        menu.IsOpen = true;
    }

    static MenuItem MenuEntry(string key, Action action)
    {
        var item = new MenuItem { Header = Loc.T(key) };
        item.Click += (_, _) => action();
        return item;
    }

    void AskDelete(PresetViewModel preset)
    {
        var answer = MessageBox.Show(this, Loc.F("deleteAsk", preset.Model.Name), "WinDock",
            MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer == MessageBoxResult.Yes) vm.DeleteCommand.Execute(preset);
    }

    string? PickSavePath(string fileName)
    {
        var dialog = new SaveFileDialog { Title = Loc.T("export"), Filter = Loc.T("shareFilter"), FileName = fileName, DefaultExt = ".json", AddExtension = true };
        return dialog.ShowDialog(this) == true ? dialog.FileName : null;
    }

    string? PickOpenPath()
    {
        var dialog = new OpenFileDialog { Title = Loc.T("importTitle"), Filter = Loc.T("shareFilter") };
        return dialog.ShowDialog(this) == true ? dialog.FileName : null;
    }

    bool ConfirmImport(WinDock.Models.Preset preset) => new ImportWindow(preset) { Owner = this }.ShowDialog() == true;

    void ShowLanguage()
    {
        FillThemes();
        EnChip.IsChecked = Loc.Instance.Language == Loc.English;
        PtChip.IsChecked = Loc.Instance.Language == Loc.Portuguese;
    }

    void ShowUsage()
    {
        var (mb, cpu) = usage.Sample(DateTime.Now);
        var culture = Loc.Instance.Culture;
        Usage.Text = Loc.F("usageNow", mb.ToString("0", culture), cpu.ToString("0.0", culture));
    }

    void OnEnglish(object sender, RoutedEventArgs e) => vm.SetLanguage(Loc.English);

    void OnPortuguese(object sender, RoutedEventArgs e) => vm.SetLanguage(Loc.Portuguese);

    void OnClose(object sender, RoutedEventArgs e) => Hide();

    void OnUpdateClick(object sender, RoutedEventArgs e) => Launcher.OpenFile(Updates.Page);
}
