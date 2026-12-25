using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Views;

public sealed class ShotsPanel : Flyout
{
    const string OpenGlyph = "\uE8B7";
    const double Thumb = 60;

    readonly ShotsWidget widget;
    readonly UniformGrid grid = new() { Columns = 3 };
    readonly TextBlock note;

    public ShotsPanel(ShotsWidget widget, string folder, bool dark) : base(dark)
    {
        this.widget = widget;
        note = Text(Loc.T("shotsEmpty"), 11, muted: true);
        note.TextWrapping = TextWrapping.Wrap;
        note.TextTrimming = TextTrimming.None;
        note.Visibility = Visibility.Collapsed;
        var title = Text(Loc.T("widget_shots"), 13, font: Display);
        title.Margin = new Thickness(0, 0, 0, 10);
        var open = Action(Loc.T("shotsOpen"), () => Launcher.OpenFile(folder), OpenGlyph);
        open.Margin = new Thickness(0, 10, 0, 0);
        SetBody(new StackPanel { Width = 300, Children = { title, grid, note, open } });
        Loading = Load(folder);
    }

    public Task Loading { get; }

    async Task Load(string folder)
    {
        var shots = await Task.Run(() => Screenshots.Thumbnails(folder));
        grid.Children.Clear();
        note.Visibility = shots.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        foreach (var shot in shots) grid.Children.Add(Cell(shot.Path, shot.Written, shot.Image));
    }

    Button Cell(string path, DateTime written, BitmapImage image)
    {
        var culture = Loc.Instance.Culture;
        var dragging = false;
        Point? start = null;
        var button = new Button
        {
            Content = new Border
            {
                BorderBrush = new SolidColorBrush(Color.FromArgb(90, 128, 128, 128)),
                BorderThickness = new Thickness(1),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new Image { Source = image, Stretch = Stretch.Uniform, MaxHeight = Thumb }
            },
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(3),
            Margin = new Thickness(3),
            Cursor = Cursors.Hand,
            ToolTip = written.ToString("g", culture)
        };
        AutomationProperties.SetName(button, Loc.F("shotName", written.ToString("dd/MM HH:mm", culture)));
        button.PreviewMouseLeftButtonDown += (_, e) =>
        {
            dragging = false;
            start = e.GetPosition(this);
        };
        button.PreviewMouseLeftButtonUp += (_, _) => start = null;
        button.PreviewMouseMove += (_, e) =>
        {
            if (start is not { } from || e.LeftButton != MouseButtonState.Pressed) return;
            var now = e.GetPosition(this);
            if (Math.Abs(now.X - from.X) < SystemParameters.MinimumHorizontalDragDistance
                && Math.Abs(now.Y - from.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            start = null;
            dragging = true;
            DragDrop.DoDragDrop(button, new DataObject(DataFormats.FileDrop, new[] { path }), DragDropEffects.Copy);
        };
        button.Click += (_, _) =>
        {
            if (!dragging) widget.Copy(path);
        };
        button.PreviewKeyDown += (_, e) =>
        {
            dragging = false;
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            widget.Copy(path);
        };
        return button;
    }
}
