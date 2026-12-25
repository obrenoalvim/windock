using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Views;

public sealed class PasswordPanel : Flyout
{
    readonly PasswordWidget widget;
    readonly TextBlock output = new() { FontFamily = new FontFamily("Consolas"), FontSize = 15, MinHeight = 54, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) };
    readonly Slider length;
    readonly TextBlock lengthValue;
    readonly CheckBox upper, digits, symbols, ambiguous;
    string password = "";

    public PasswordPanel(PasswordWidget widget, bool dark) : base(dark)
    {
        this.widget = widget;
        output.Foreground = Ink;

        length = new Slider
        {
            Minimum = Passwords.MinLength,
            Maximum = Passwords.MaxLength,
            Value = widget.Options.Length,
            IsSnapToTickEnabled = true,
            TickFrequency = 1,
            Width = 190,
            VerticalAlignment = VerticalAlignment.Center,
            Style = (Style)Application.Current.FindResource("FlatSlider")
        };
        AutomationProperties.SetName(length, Loc.T("passwordLength"));
        var lengthLabel = Text(Loc.T("passwordLength"), 11, muted: true);
        lengthLabel.Width = 80;
        lengthValue = Text("", 11);
        lengthValue.Width = 28;
        lengthValue.TextAlignment = TextAlignment.Right;
        var lengthRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(0, 0, 0, 10),
            Children = { lengthLabel, length, lengthValue }
        };

        upper = Check("passwordUpper", widget.Options.Upper);
        digits = Check("passwordDigits", widget.Options.Digits);
        symbols = Check("passwordSymbols", widget.Options.Symbols);
        ambiguous = Check("passwordAmbiguous", widget.Options.AvoidAmbiguous);

        var generate = Action(Loc.T("passwordNew"), Regenerate);
        var copy = Action(Loc.T("passwordCopy"), () => widget.Copy(password));
        copy.Margin = new Thickness(8, 0, 0, 0);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12), Children = { generate, copy } };

        var title = Text(Loc.T("widget_password"), 13, font: Display);
        title.Margin = new Thickness(0, 0, 0, 10);
        SetBody(new StackPanel { Width = 320, Children = { title, output, buttons, lengthRow, upper, digits, symbols, ambiguous } });

        Regenerate();
        length.ValueChanged += (_, _) => Changed();
        upper.Click += (_, _) => Changed();
        digits.Click += (_, _) => Changed();
        symbols.Click += (_, _) => Changed();
        ambiguous.Click += (_, _) => Changed();
    }

    CheckBox Check(string name, bool on)
    {
        var box = new CheckBox { Content = Loc.T(name), IsChecked = on, Foreground = Ink, Margin = new Thickness(0, 0, 0, 6) };
        AutomationProperties.SetName(box, Loc.T(name));
        return box;
    }

    PasswordOptions Options() => new(
        (int)Math.Round(length.Value),
        upper.IsChecked == true,
        digits.IsChecked == true,
        symbols.IsChecked == true,
        ambiguous.IsChecked == true);

    void Changed()
    {
        widget.Set(Options());
        Regenerate();
    }

    void Regenerate()
    {
        password = Passwords.Generate(Options());
        output.Text = password;
        lengthValue.Text = ((int)Math.Round(length.Value)).ToString();
    }
}
