using System.Windows;
using System.Windows.Input;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Views;

public partial class WidgetSettingsWindow : Window
{
    readonly WidgetTile widget;

    WidgetSettingsWindow(WidgetTile widget)
    {
        this.widget = widget;
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height;
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
        Loc.Instance.PropertyChanged += OnLanguage;
        Closed += (_, _) => Loc.Instance.PropertyChanged -= OnLanguage;
        Fill();
    }

    public static void Open(WidgetTile widget)
    {
        var window = Application.Current.Windows.OfType<WidgetSettingsWindow>().FirstOrDefault(w => w.widget == widget)
            ?? new WidgetSettingsWindow(widget);
        window.Show();
        window.Topmost = true;
        window.Activate();
        window.Topmost = false;
    }

    void OnLanguage(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => Fill();

    void Fill() => DataContext = new WidgetSettings(widget.Spec, widget.Commit);

    void OnHeaderDrag(object sender, MouseButtonEventArgs e) => DragMove();

    void OnClose(object sender, RoutedEventArgs e) => Close();
}
