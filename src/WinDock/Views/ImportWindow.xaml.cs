using System.Windows;
using System.Windows.Input;
using WinDock.Services;

namespace WinDock.Views;

public partial class ImportWindow : Window
{
    public ImportWindow(WinDock.Models.Preset preset)
    {
        InitializeComponent();
        var programs = PinGroups.Flatten(preset.Items).Where(i => !i.Separator).ToList();
        Summary.Text = preset.Name + "  ·  " + (programs.Count == 1 ? Loc.T("countOne") : Loc.F("countMany", programs.Count));
        Programs.ItemsSource = programs.Select(i => new ImportLine(i.Name, i.Target, i.Args ?? "")).ToList();
    }

    public sealed record ImportLine(string Name, string Target, string Args);

    void OnDrag(object sender, MouseButtonEventArgs e) => DragMove();

    void OnImport(object sender, RoutedEventArgs e) => DialogResult = true;

    void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;
}
