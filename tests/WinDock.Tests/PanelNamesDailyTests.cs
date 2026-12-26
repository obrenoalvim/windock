using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;
using WinDock.Views;

namespace WinDock.Tests;

[Collection("Language")]
public class PanelNamesDailyTests
{
    [Fact]
    public void Every_focusable_control_in_the_panels_has_a_real_name()
    {
        var root = Path.Combine(Path.GetTempPath(), "windock-names-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var file = Path.Combine(root, "relatorio.txt");
            File.WriteAllText(file, "x");
            List<string> problems = [];
            HashSet<string> names = [];
            Sta(() =>
            {
                var shelf = new ShelfWidget("shelf", new WidgetSpec { Kind = WidgetSpec.Shelf });
                shelf.Add([file]);
                var todo = new TodoWidget("todo", new WidgetSpec { Kind = WidgetSpec.Todo });
                todo.Set([new TodoItem("comprar pão", false), new TodoItem("pagar conta", true)]);
                var note = new NoteWidget("note", new WidgetSpec { Kind = WidgetSpec.Note });
                var music = new MusicWidget("music", new WidgetSpec { Kind = WidgetSpec.Music });
                var panels = new (string Label, Flyout Panel)[]
                {
                    ("tray", new TrayPanel(true, () => { })),
                    ("todo", new TodoPanel(todo, true)),
                    ("note", new NotePanel(note, true)),
                    ("shelf", new ShelfPanel(shelf, true, _ => { })),
                    ("stack", new StackWindow(root, true)),
                    ("music", new MusicPanel(music, true)),
                };
                foreach (var (label, panel) in panels)
                {
                    var body = (FrameworkElement)panel.Content;
                    body.Measure(new Size(400, 900));
                    body.Arrange(new Rect(0, 0, 400, 900));
                    body.UpdateLayout();
                    foreach (var control in Focusables(body))
                    {
                        var name = AutomationProperties.GetName(control);
                        if (name.Count(char.IsLetter) < 2) problems.Add($"{label}: {control.GetType().Name} sem nome");
                        names.Add(name);
                    }
                }
            });
            Assert.Empty(problems);
            Assert.Contains(Loc.T("widget_note"), names);
            Assert.Contains(Loc.T("todoNew"), names);
            Assert.Contains(Loc.F("todoDoneOf", "comprar pão"), names);
            Assert.Contains(Loc.F("todoReopenOf", "pagar conta"), names);
            Assert.Contains(Loc.F("clipRemove", "comprar pão"), names);
            Assert.Contains(Loc.F("shelfSelectOf", "relatorio.txt"), names);
            Assert.Contains(Loc.F("clipRemove", "relatorio.txt"), names);
            Assert.Contains(Loc.F("openOf", "relatorio.txt"), names);
            Assert.Contains(Loc.T("shelfCopy"), names);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Clicking_the_todo_row_outside_its_buttons_still_toggles_the_task()
    {
        var todo = new TodoWidget("todo", new WidgetSpec { Kind = WidgetSpec.Todo });
        todo.Set([new TodoItem("comprar pão", false)]);
        Sta(() =>
        {
            var body = (FrameworkElement)new TodoPanel(todo, true).Content;
            body.Measure(new Size(400, 900));
            body.Arrange(new Rect(0, 0, 400, 900));
            body.UpdateLayout();
            var row = Descendants(body).OfType<Border>().Single(b => b.Padding == new Thickness(4, 5, 4, 5));
            row.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
        });
        Assert.True(todo.Items[0].Done);
    }

    [Fact]
    public void Enter_on_a_focused_task_toggles_it_once()
    {
        var todo = new TodoWidget("todo", new WidgetSpec { Kind = WidgetSpec.Todo });
        todo.Set([new TodoItem("comprar pão", false)]);
        Sta(() =>
        {
            var panel = new TodoPanel(todo, true);
            panel.Show();
            panel.UpdateLayout();
            var toggle = Descendants(panel).OfType<Button>().Single(b => AutomationProperties.GetName(b) == Loc.F("todoDoneOf", "comprar pão"));
            toggle.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(toggle)!, 0, Key.Enter) { RoutedEvent = Keyboard.KeyDownEvent });
            panel.Close();
        });
        Assert.True(todo.Items[0].Done);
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
