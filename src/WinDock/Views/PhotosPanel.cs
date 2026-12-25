using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Views;

public sealed class PhotosPanel : Flyout
{
    const string PreviousGlyph = "\uE76B";
    const string NextGlyph = "\uE76C";
    const string OpenGlyph = "\uE8A7";
    const string FolderGlyph = "\uE8B7";

    readonly PhotosWidget widget;
    readonly Image picture = new() { Stretch = Stretch.Uniform, Height = 200 };
    readonly TextBlock empty;
    readonly TextBlock name;
    readonly Border[] needsPhoto;
    bool choosing;

    public PhotosPanel(PhotosWidget widget, bool dark) : base(dark)
    {
        this.widget = widget;
        var title = Text(Loc.T("widget_photos"), 13, font: Display);
        title.Margin = new Thickness(0, 0, 0, 10);
        empty = Text(Loc.T("photosEmpty"), 11, muted: true);
        empty.TextWrapping = TextWrapping.Wrap;
        empty.TextTrimming = TextTrimming.None;
        name = Text("", 10.5, muted: true);
        var previous = Action(Loc.T("photosPrevious"), () => widget.Step(-1), PreviousGlyph);
        var next = Action(Loc.T("photosNext"), () => widget.Step(1), NextGlyph);
        var open = Action(Loc.T("photosOpen"), () => Launcher.OpenFile(widget.Current!), OpenGlyph);
        var reveal = Action(Loc.T("photosReveal"), () => Launcher.Reveal(widget.Current!), FolderGlyph);
        var choose = Action(Loc.T("photosChoose"), Choose, FolderGlyph);
        needsPhoto = [previous, next, open, reveal];
        empty.Margin = new Thickness(0, 0, 0, 10);
        name.Margin = new Thickness(0, 6, 0, 10);
        var actions = new WrapPanel();
        foreach (var button in new[] { previous, next, open, reveal, choose })
        {
            button.Margin = new Thickness(0, 0, 6, 6);
            actions.Children.Add(button);
        }
        SetBody(new StackPanel { Width = 300, Children = { title, picture, empty, name, actions } });
        widget.Changed += Refresh;
        Closed += (_, _) => widget.Changed -= Refresh;
        Refresh();
    }

    void Refresh()
    {
        var shown = widget.Current is not null;
        picture.Source = widget.Image;
        picture.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        empty.Visibility = shown ? Visibility.Collapsed : Visibility.Visible;
        name.Text = widget.Current is { } file ? Path.GetFileName(file) : "";
        name.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        foreach (var row in needsPhoto) row.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
    }

    void Choose()
    {
        if (choosing) return;
        choosing = true;
        Closed += (_, _) => Application.Current.Dispatcher.BeginInvoke(PickFolder);
        SafeClose();
    }

    void PickFolder()
    {
        var dialog = new OpenFolderDialog { Title = Loc.T("photosChoose"), InitialDirectory = widget.Folder };
        if (dialog.ShowDialog() == true) widget.Choose(dialog.FolderName);
    }
}
