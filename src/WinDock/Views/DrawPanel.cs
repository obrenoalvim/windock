using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Views;

public sealed class DrawPanel : Flyout
{
    readonly DrawWidget widget;
    readonly ComboBox mode;
    readonly StackPanel sidesRow;
    readonly Slider sides;
    readonly TextBlock sidesValue;
    readonly StackPanel listSection;
    readonly TextBox options;
    readonly CheckBox unique;
    readonly Button roll;
    readonly Button restart;
    readonly TextBlock result;
    readonly TextBlock message;
    readonly StackPanel recent = new();

    public DrawPanel(DrawWidget widget, bool dark) : base(dark)
    {
        this.widget = widget;

        mode = new ComboBox
        {
            Style = (Style)Application.Current.FindResource("FlatCombo"),
            Width = 200,
            Background = Track,
            BorderBrush = Track,
            Foreground = Ink,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 0, 0, 10),
            ItemsSource = Draws.Modes.Select(ModeName).ToList(),
            SelectedIndex = Array.IndexOf(Draws.Modes, widget.Mode)
        };
        AutomationProperties.SetName(mode, Loc.T("drawMode"));
        mode.SelectionChanged += (_, _) =>
        {
            widget.SetMode(Draws.Modes[mode.SelectedIndex]);
            Refresh();
        };

        sides = new Slider
        {
            Minimum = Draws.MinSides,
            Maximum = Draws.MaxSides,
            Value = widget.Sides,
            IsSnapToTickEnabled = true,
            TickFrequency = 1,
            Width = 200,
            VerticalAlignment = VerticalAlignment.Center,
            Style = (Style)Application.Current.FindResource("FlatSlider")
        };
        AutomationProperties.SetName(sides, Loc.T("drawSides"));
        sidesValue = Text("", 11);
        sidesValue.Width = 28;
        sidesValue.TextAlignment = TextAlignment.Right;
        sides.ValueChanged += (_, _) =>
        {
            widget.SetSides((int)Math.Round(sides.Value));
            Refresh();
        };
        sidesRow = new StackPanel
        {
            Children =
            {
                Label(Loc.T("drawSides")),
                new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10), Children = { sides, sidesValue } }
            }
        };

        options = Field(new TextBox
        {
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            MaxHeight = 140,
            Text = widget.Entries,
            Margin = new Thickness(0, 0, 0, 8)
        });
        AutomationProperties.SetName(options, Loc.T("drawOptions"));
        options.TextChanged += (_, _) =>
        {
            widget.SetOptions(options.Text);
            Refresh();
        };

        unique = new CheckBox { Content = Loc.T("drawUnique"), IsChecked = widget.Unique, Foreground = Ink, Margin = new Thickness(0, 0, 0, 8) };
        AutomationProperties.SetName(unique, Loc.T("drawUnique"));
        unique.Click += (_, _) =>
        {
            widget.Unique = unique.IsChecked == true;
            Refresh();
        };

        restart = Command(Loc.T("drawRestart"), () =>
        {
            widget.Restart();
            Refresh();
        });
        restart.Margin = new Thickness(0, 0, 0, 12);
        listSection = new StackPanel
        {
            Children =
            {
                Label(Loc.T("drawOptions")),
                options,
                unique,
                restart
            }
        };

        roll = Command(Loc.T("drawRoll"), Roll);
        roll.Margin = new Thickness(0, 0, 0, 12);

        result = Text("", 26, font: Display);
        result.TextWrapping = TextWrapping.Wrap;
        result.TextTrimming = TextTrimming.None;
        result.MinHeight = 40;
        result.Margin = new Thickness(0, 4, 0, 4);
        AutomationProperties.SetLiveSetting(result, AutomationLiveSetting.Assertive);

        message = Text("", 10.5, muted: true);
        message.TextWrapping = TextWrapping.Wrap;
        message.TextTrimming = TextTrimming.None;
        message.Margin = new Thickness(0, 0, 0, 8);

        var title = Text(Loc.T("widget_draw"), 13, font: Display);
        title.Margin = new Thickness(0, 0, 0, 10);
        SetBody(new StackPanel
        {
            Width = 300,
            Children =
            {
                title,
                Label(Loc.T("drawMode")), mode,
                sidesRow,
                listSection,
                roll,
                result,
                message,
                recent
            }
        });
        Refresh();
        Loaded += (_, _) => roll.Focus();
    }

    static string ModeName(string mode) => mode switch
    {
        Draws.Coin => Loc.T("drawModeCoin"),
        Draws.Die => Loc.T("drawModeDie"),
        _ => Loc.T("drawModeList")
    };

    TextBlock Label(string text)
    {
        var label = Text(text, 10, muted: true);
        label.Margin = new Thickness(0, 0, 0, 3);
        return label;
    }

    Button Command(string label, Action click)
    {
        var button = Bare(new Border
        {
            Padding = new Thickness(10, 7, 12, 7),
            CornerRadius = new CornerRadius(10),
            BorderBrush = Track,
            BorderThickness = new Thickness(1),
            Child = Text(label, 11)
        }, label, click);
        button.HorizontalAlignment = HorizontalAlignment.Left;
        button.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            click();
        };
        return button;
    }

    void Roll()
    {
        var rolled = widget.Roll();
        Refresh();
        if (rolled is not null) UIElementAutomationPeer.CreatePeerForElement(result).RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    void Refresh()
    {
        var list = widget.Mode == Draws.List;
        sidesRow.Visibility = widget.Mode == Draws.Die ? Visibility.Visible : Visibility.Collapsed;
        listSection.Visibility = list ? Visibility.Visible : Visibility.Collapsed;
        restart.Visibility = widget.Unique ? Visibility.Visible : Visibility.Collapsed;
        sidesValue.Text = widget.Sides.ToString();

        var few = list && widget.Options.Count < Draws.MinOptions;
        var spent = widget.AllDrawn;
        roll.IsEnabled = !few && !spent;
        message.Text = few ? Loc.T("drawNeedTwo") : spent ? Loc.T("drawAllOut") : "";
        result.Text = widget.Recent.FirstOrDefault() ?? "";

        recent.Children.Clear();
        if (widget.Recent.Count == 0) return;
        recent.Children.Add(Label(Loc.T("drawRecent")));
        foreach (var item in widget.Recent) recent.Children.Add(Text(item, 11.5));
    }
}
