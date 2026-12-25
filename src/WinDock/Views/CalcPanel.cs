using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Views;

public sealed class CalcPanel : Flyout
{
    readonly CalcWidget widget;
    readonly TextBox input;
    readonly TextBlock result;
    readonly StackPanel recent = new();
    decimal? shown;

    public CalcPanel(CalcWidget widget, bool dark) : base(dark)
    {
        this.widget = widget;
        input = Field(new TextBox { MaxLength = Calc.MaxLength, Margin = new Thickness(0, 0, 0, 8) });
        AutomationProperties.SetName(input, Loc.T("calcInput"));
        input.TextChanged += (_, _) => Refresh();
        input.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            Submit();
        };

        result = Text(Calc.Empty, 26, font: Display);
        result.Cursor = Cursors.Hand;
        result.ToolTip = Loc.T("calcResultHint");
        result.MouseLeftButtonUp += (_, _) =>
        {
            if (shown is { } number) widget.Copy(Calc.Plain(number, Loc.Instance.Culture));
        };
        var fit = new Viewbox { Child = result, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0) };

        var title = Text(Loc.T("widget_calc"), 13, font: Display);
        title.Margin = new Thickness(0, 0, 0, 10);
        SetBody(new StackPanel { Width = 300, Children = { title, input, fit, recent } });
        ShowRecent();
        Loaded += (_, _) => input.Focus();
    }

    void Refresh()
    {
        var (value, undefined) = Calc.Evaluate(input.Text);
        shown = value;
        result.Text = value is { } number ? Calc.Format(number, Loc.Instance.Culture) : (undefined ? Loc.T("calcUndefined") : Calc.Empty);
    }

    void Submit()
    {
        if (shown is not { } number) return;
        widget.Copy(Calc.Plain(number, Loc.Instance.Culture));
        widget.Remember(input.Text.Trim());
        ShowRecent();
    }

    void ShowRecent()
    {
        recent.Children.Clear();
        if (widget.Recent.Count == 0) return;
        var title = Text(Loc.T("calcRecent"), 10, muted: true);
        title.Margin = new Thickness(0, 10, 0, 4);
        recent.Children.Add(title);
        foreach (var expression in widget.Recent) recent.Children.Add(Row(expression));
    }

    Border Row(string expression)
    {
        var row = new Border
        {
            Padding = new Thickness(4, 5, 4, 5),
            CornerRadius = new CornerRadius(8),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            Child = Text(expression, 11.5)
        };
        row.MouseEnter += (_, _) => row.Background = Hover;
        row.MouseLeave += (_, _) => row.Background = Brushes.Transparent;
        row.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            input.Text = expression;
            input.CaretIndex = expression.Length;
        };
        return row;
    }
}
