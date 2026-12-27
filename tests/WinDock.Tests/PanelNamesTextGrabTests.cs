using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;
using WinDock.Views;

namespace WinDock.Tests;

[Collection("Language")]
public class PanelNamesTextGrabTests
{
    const string First = "primeiro texto copiado da tela";
    const string Second = "segundo texto";

    [Fact]
    public void Every_focusable_control_in_the_text_grab_panel_has_a_real_name()
    {
        List<string> problems = [];
        HashSet<string> names = [];
        Sta(() =>
        {
            var body = Body(Widget());
            foreach (var control in Focusables(body))
            {
                var name = AutomationProperties.GetName(control);
                if (name.Count(char.IsLetter) < 2) problems.Add($"{control.GetType().Name} sem nome");
                names.Add(name);
            }
        });
        Assert.Empty(problems);
        Assert.Contains(Loc.F("textGrabCopyOf", First), names);
        Assert.Contains(Loc.F("textGrabCopyOf", Second), names);
        Assert.Contains(Loc.T("clipClear"), names);
    }

    [Fact]
    public void Clicking_clear_empties_the_recent_texts_and_redraws_without_error()
    {
        var widget = Widget();
        Sta(() =>
        {
            var body = Body(widget);
            var clear = Descendants(body).OfType<Button>().Single(b => AutomationProperties.GetName(b) == Loc.T("clipClear"));
            clear.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        });
        Assert.Empty(widget.Recent);
    }

    static TextGrabWidget Widget()
    {
        var history = new TextGrabHistory();
        history.Add(Second);
        history.Add(First);
        return new TextGrabWidget("grab", new WidgetSpec { Kind = WidgetSpec.TextGrab }, history, _ => Task.FromException<ScreenRead>(new InvalidOperationException()), _ => true);
    }

    static FrameworkElement Body(TextGrabWidget widget)
    {
        var body = (FrameworkElement)new TextGrabPanel(widget, true).Content;
        body.Measure(new Size(400, 900));
        body.Arrange(new Rect(0, 0, 400, 900));
        body.UpdateLayout();
        return body;
    }

    static IEnumerable<DependencyObject> Focusables(DependencyObject root) =>
        Descendants(root).Where(e => e is UIElement { Focusable: true } and (ButtonBase or TextBoxBase or Slider or ComboBox));

    static void Sta(Action act)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                if (app.Resources.MergedDictionaries.Count == 0)
                    app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/WinDock;component/Themes/Theme.xaml") });
                act();
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
    }

    static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (var i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var deeper in Descendants(child)) yield return deeper;
        }
    }
}
