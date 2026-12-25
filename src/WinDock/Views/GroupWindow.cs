using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Views;

public sealed class GroupWindow : Flyout
{
    readonly List<Button> rows = [];
    int focus;

    public GroupWindow(GroupTile group, bool dark, Action<AppTile, MouseButton> pick) : base(dark)
    {
        var body = new StackPanel { Width = 240, Margin = new Thickness(2, 0, 2, 0) };
        body.Children.Add(Text(group.Name, 13, font: Display));
        body.Children.Add(new Border { Height = 10 });
        foreach (var app in group.Members) body.Children.Add(Row(app, pick));
        SetBody(body);
        Loaded += (_, _) => rows.FirstOrDefault()?.Focus();
        KeyDown += (_, e) =>
        {
            if (rows.Count == 0 || e.Key is not (Key.Up or Key.Down)) return;
            focus = (focus + (e.Key == Key.Down ? 1 : -1) + rows.Count) % rows.Count;
            rows[focus].Focus();
            e.Handled = true;
        };
    }

    Button Row(AppTile app, Action<AppTile, MouseButton> pick)
    {
        var icon = new Image { Source = app.Icon, Width = 32, Height = 32, VerticalAlignment = VerticalAlignment.Center };
        RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.HighQuality);
        var label = new StackPanel { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        var name = Text(app.Name, 12);
        name.MaxWidth = 170;
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        label.Children.Add(name);
        label.Children.Add(Text(app.IsRunning ? Loc.T("groupOpen") : Loc.T("groupClosed"), 10, muted: true));
        var face = new Border
        {
            Padding = new Thickness(8),
            CornerRadius = new CornerRadius(10),
            Background = Brushes.Transparent,
            Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { icon, label } }
        };
        var button = Bare(face, app.Name, () =>
        {
            pick(app, MouseButton.Left);
            SafeClose();
        });
        button.PreviewMouseDown += (_, e) =>
        {
            if (e.ChangedButton is not (MouseButton.Middle or MouseButton.Right)) return;
            e.Handled = true;
            pick(app, e.ChangedButton);
            SafeClose();
        };
        button.MouseEnter += (_, _) => face.Background = Hover;
        button.MouseLeave += (_, _) => face.Background = Brushes.Transparent;
        button.GotKeyboardFocus += (_, _) => face.Background = Hover;
        button.LostKeyboardFocus += (_, _) => face.Background = Brushes.Transparent;
        rows.Add(button);
        return button;
    }
}
