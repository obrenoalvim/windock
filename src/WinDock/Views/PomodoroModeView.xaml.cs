using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using WinDock.ViewModels;

namespace WinDock.Views;

public partial class PomodoroModeView : UserControl
{
    public PomodoroModeView() => InitializeComponent();

    void OnPick(object sender, MouseButtonEventArgs e) => Pick(sender);

    void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Space)) return;
        e.Handled = true;
        Pick(sender);
    }

    static void Pick(object sender)
    {
        if (((FrameworkElement)sender).DataContext is ModeCard card) card.Pick();
    }
}
