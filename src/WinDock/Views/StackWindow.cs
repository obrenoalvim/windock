using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using WinDock.Services;

namespace WinDock.Views;

public sealed class StackWindow : Flyout
{
    const int Columns = 4, Max = 16;
    const double Cell = 92;

    readonly string path;
    Point? pressed;

    public Action<DependencyObject, string> StartDrag { get; set; } = (source, file) =>
        DragDrop.DoDragDrop(source, new DataObject(DataFormats.FileDrop, new[] { file }), DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link);

    public Func<MouseEventArgs, IInputElement, Point> PointerPosition { get; set; } = (e, relativeTo) => e.GetPosition(relativeTo);

    public StackWindow(FolderStack folder, bool dark) : this(folder.Path, dark) { }

    public StackWindow(string path, bool dark) : base(dark)
    {
        this.path = path;
        SetBody(Build());
    }

    UIElement Build()
    {
        var header = new DockPanel { Margin = new Thickness(2, 0, 0, 12), LastChildFill = true };
        var link = Text(Loc.T("openInExplorer"), 11, muted: true);
        var open = Bare(link, Loc.T("openInExplorer"), OpenFolder);
        open.MouseEnter += (_, _) => link.Foreground = Ink;
        open.MouseLeave += (_, _) => link.Foreground = Muted;
        open.GotKeyboardFocus += (_, _) => link.Foreground = Ink;
        open.LostKeyboardFocus += (_, _) => link.Foreground = Muted;
        DockPanel.SetDock(open, Dock.Right);
        header.Children.Add(open);
        var title = Text(System.IO.Path.GetFileName(path.TrimEnd('\\')) is { Length: > 0 } name ? name : path, 13, font: Display);
        title.Margin = new Thickness(0, 0, 18, 0);
        header.Children.Add(title);

        var grid = new WrapPanel { Width = Columns * Cell };
        var entries = FolderStack.Entries(path, Max);
        foreach (var entry in entries) grid.Children.Add(Tile(entry));
        if (entries.Count == 0)
        {
            var empty = Text(Loc.T("emptyFolder"), 11, muted: true);
            empty.Margin = new Thickness(6, 8, 6, 12);
            grid.Children.Add(empty);
        }

        return new StackPanel { Children = { header, grid } };
    }

    void OpenFolder()
    {
        Launcher.OpenFile(path);
        SafeClose();
    }

    UIElement Tile(FolderEntry entry)
    {
        var icon = new Image { Source = ShellIcons.Thumbnail(entry.Path, 96) ?? ShellIcons.ForPath(entry.Path, 96), Width = 52, Height = 52 };
        RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.HighQuality);
        var name = Text(entry.Name, 10);
        name.TextAlignment = TextAlignment.Center;
        name.TextWrapping = TextWrapping.Wrap;
        name.MaxHeight = 28;
        name.Margin = new Thickness(0, 6, 0, 0);
        var cell = new Border
        {
            Width = Cell - 4,
            Margin = new Thickness(2),
            Padding = new Thickness(4, 8, 4, 6),
            CornerRadius = new CornerRadius(10),
            Background = Brushes.Transparent,
            ToolTip = entry.Name,
            Child = new StackPanel { Children = { icon, name } }
        };
        void Open()
        {
            Launcher.OpenFile(entry.Path);
            SafeClose();
        }
        var tile = Bare(cell, Loc.F("openOf", entry.Name), Open);
        tile.MouseEnter += (_, _) => cell.Background = Hover;
        tile.MouseLeave += (_, _) =>
        {
            cell.Background = Brushes.Transparent;
            pressed = null;
        };
        tile.GotKeyboardFocus += (_, _) => cell.Background = Hover;
        tile.LostKeyboardFocus += (_, _) => cell.Background = Brushes.Transparent;
        tile.PreviewMouseLeftButtonDown += (_, e) => pressed = PointerPosition(e, this);
        tile.PreviewMouseLeftButtonUp += (_, _) => pressed = null;
        tile.PreviewMouseMove += (_, e) =>
        {
            if (pressed is not { } start || e.LeftButton != MouseButtonState.Pressed) return;
            var now = PointerPosition(e, this);
            if (Math.Abs(now.X - start.X) < 6 && Math.Abs(now.Y - start.Y) < 6) return;
            pressed = null;
            tile.ReleaseMouseCapture();
            StartDrag(tile, entry.Path);
        };
        tile.MouseRightButtonUp += (_, _) =>
        {
            Launcher.Reveal(entry.Path);
            SafeClose();
        };
        return tile;
    }
}
