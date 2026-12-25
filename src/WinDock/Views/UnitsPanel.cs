using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Views;

public sealed class UnitsPanel : Flyout
{
    readonly UnitsWidget widget;
    readonly ComboBox kind, source, target;
    readonly TextBox number;
    readonly TextBlock result;
    bool filling;

    public UnitsPanel(UnitsWidget widget, bool dark) : base(dark)
    {
        this.widget = widget;
        kind = Picker("unitsKind", 360);
        kind.ItemsSource = Units.All.Select(q => Loc.T("quantity_" + q.Id)).ToList();
        source = Picker("unitsFrom", 138);
        target = Picker("unitsTo", 138);
        number = Field(new TextBox { Margin = new Thickness(0, 0, 0, 8) });
        AutomationProperties.SetName(number, Loc.T("unitsNumber"));
        result = Text(Units.Empty, 26, font: Display);
        result.Cursor = Cursors.Hand;
        result.ToolTip = Loc.T("unitsResultHint");
        result.MouseLeftButtonUp += (_, _) =>
        {
            if (result.Text != Units.Empty) widget.Copy(result.Text);
        };

        var swap = Action(Loc.T("unitsSwap"), Swap);
        swap.Margin = new Thickness(6, 0, 6, 8);
        swap.VerticalAlignment = VerticalAlignment.Center;
        var pair = new StackPanel { Orientation = Orientation.Horizontal, Children = { source, swap, target } };
        var fit = new Viewbox { Child = result, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0) };

        var title = Text(Loc.T("widget_units"), 13, font: Display);
        title.Margin = new Thickness(0, 0, 0, 10);
        SetBody(new StackPanel { Width = 360, Children = { title, kind, number, pair, fit } });

        var (quantity, from, to) = widget.Pair;
        Fill(quantity, from, to);
        kind.SelectionChanged += (_, _) =>
        {
            if (filling) return;
            var chosen = Units.All[kind.SelectedIndex];
            Fill(chosen, chosen.Units[0].Id, chosen.Units[1].Id);
            Save();
        };
        source.SelectionChanged += (_, _) => Changed();
        target.SelectionChanged += (_, _) => Changed();
        number.TextChanged += (_, _) => Refresh();
        Loaded += (_, _) => number.Focus();
    }

    ComboBox Picker(string name, double width)
    {
        var box = new ComboBox { Style = (Style)Application.Current.FindResource("FlatCombo"), Width = width, Background = Track, BorderBrush = Track, Foreground = Ink, Margin = new Thickness(0, 0, 0, 8) };
        AutomationProperties.SetName(box, Loc.T(name));
        return box;
    }

    void Fill(Quantity quantity, string from, string to)
    {
        filling = true;
        kind.SelectedIndex = Array.FindIndex(Units.All, q => q.Id == quantity.Id);
        var labels = quantity.Units.Select(u => Loc.T("unit_" + u.Id)).ToList();
        source.ItemsSource = labels;
        target.ItemsSource = labels;
        source.SelectedIndex = Array.FindIndex(quantity.Units, u => u.Id == from);
        target.SelectedIndex = Array.FindIndex(quantity.Units, u => u.Id == to);
        filling = false;
        Refresh();
    }

    void Swap()
    {
        var quantity = Units.All[kind.SelectedIndex];
        Fill(quantity, quantity.Units[target.SelectedIndex].Id, quantity.Units[source.SelectedIndex].Id);
        Save();
    }

    void Changed()
    {
        if (filling) return;
        Save();
        Refresh();
    }

    void Save()
    {
        var quantity = Units.All[kind.SelectedIndex];
        widget.Set(quantity, quantity.Units[source.SelectedIndex].Id, quantity.Units[target.SelectedIndex].Id);
    }

    void Refresh()
    {
        var quantity = Units.All[kind.SelectedIndex];
        result.Text = Units.Show(quantity.Id, quantity.Units[source.SelectedIndex].Id, quantity.Units[target.SelectedIndex].Id, number.Text, Loc.Instance.Culture);
    }
}
