using System.Windows;
using System.Windows.Controls;
using WinDock.Models;
using WinDock.ViewModels;

namespace WinDock.Views;

public sealed class FaceSelector : DataTemplateSelector
{
    public DataTemplate? Compact { get; set; }
    public DataTemplate? MusicPause { get; set; }
    public DataTemplate? MusicFull { get; set; }
    public DataTemplate? MusicBackdrop { get; set; }
    public DataTemplate? SideSystem { get; set; }
    public DataTemplate? SideSeparator { get; set; }
    public bool On { get; set; } = true;
    public bool Vertical { get; set; }

    public override DataTemplate? SelectTemplate(object item, DependencyObject container) =>
        item is WidgetTile { Wide: true } w && (Vertical || w.Square(On)) ? Compact
        : item is SystemTile && Vertical ? SideSystem
        : item is SeparatorTile && Vertical ? SideSeparator
        : item is MusicWidget music ? music.Spec.Size switch
        {
            WidgetSpec.FullSize => MusicFull,
            WidgetSpec.BackdropSize => MusicBackdrop,
            _ => MusicPause
        }
        : null;
}
