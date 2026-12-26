using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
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
public class PanelNamesToolsTests
{
    [Fact]
    public void Convert_panel_names_queue_and_history_controls() => OnSta(() =>
    {
        var widget = Converting();
        Items<ConvertJob>(widget, "queue").AddRange([new ConvertJob(@"C:\x\clipe.mp4", Png, 10), new ConvertJob(@"C:\x\foto.bmp", Png, 0)]);
        Items<ConvertJob>(widget, "history").AddRange(
        [
            new ConvertJob(@"C:\x\a.bmp", Png, 0) { Stage = ConvertStage.Done, Output = @"C:\x\a.png" },
            new ConvertJob(@"C:\x\b.bmp", Png, 0) { Stage = ConvertStage.Failed, Error = "erro" }
        ]);
        Set(widget, "draining", true);
        var names = Check(new ConvertPanel(widget, true));
        Assert.Contains($"{Loc.T("convertCancel")}: clipe.mp4", names);
        Assert.Contains($"{Loc.T("uninstallRemoveQueued")}: foto.bmp", names);
        Assert.Contains($"{Loc.T("convertOpenFolder")}: a.png", names);
        Assert.Contains($"{Loc.T("uninstallClear")}: {Loc.T("uninstallRecent")}", names);
    });

    [Fact]
    public void Uninstall_panel_names_queue_skip_and_history_controls() => OnSta(() =>
    {
        var widget = Uninstalling();
        Items<UninstallJob>(widget, "queue").AddRange([UninstallJob.Recycle(@"C:\x\um.txt"), UninstallJob.Recycle(@"C:\x\dois.txt")]);
        Items<UninstallJob>(widget, "history").Add(UninstallJob.Recycle(@"C:\x\tres.txt"));
        Set(widget, "draining", true);
        using var skipping = new CancellationTokenSource();
        Set(widget, "skipping", skipping);
        var names = Check(new UninstallPanel(widget, true));
        Assert.Contains($"{Loc.T("uninstallSkip")}: um.txt", names);
        Assert.Contains($"{Loc.T("uninstallRemoveQueued")}: dois.txt", names);
        Assert.Contains($"{Loc.T("uninstallClear")}: {Loc.T("uninstallRecent")}", names);
    });

    [Fact]
    public void Cleanup_panel_names_checkboxes_and_buttons() => OnSta(() =>
    {
        var widget = Cleaner();
        var names = Check(new CleanupPanel(widget, true));
        Assert.Contains(Loc.F("cleanupSelectOf", widget.Categories[0].Label), names);
        Assert.Contains(Loc.F("cleanupRun", Cleanup.Bytes(widget.SelectedSize)), names);
        Assert.Contains(Loc.T("cleanupRescan"), names);
    });

    [Fact]
    public void Results_that_show_up_by_themselves_are_live_regions() => OnSta(() =>
    {
        var convert = Converting();
        var converting = new ConvertPanel(convert, true);
        var converted = new ConvertJob(@"C:\x\a.bmp", Png, 0) { Stage = ConvertStage.Failed, Error = "erro" };
        Items<ConvertJob>(convert, "history").Add(converted);
        AssertLive(converting, ConvertWidget.Message(converted));

        var uninstall = Uninstalling();
        var uninstalling = new UninstallPanel(uninstall, true);
        var removed = UninstallJob.Recycle(@"C:\x\um.txt");
        removed.Stage = UninstallStage.Done;
        Items<UninstallJob>(uninstall, "history").Add(removed);
        AssertLive(uninstalling, UninstallWidget.Message(removed));

        var cleanup = Cleaner();
        var cleaning = new CleanupPanel(cleanup, true);
        var result = new CleanupResult(1024, 0, 0);
        typeof(CleanupWidget).GetProperty(nameof(CleanupWidget.Last))!.SetValue(cleanup, result);
        AssertLive(cleaning, CleanupWidget.Summary(result));
    });

    [Fact]
    public void Cleanup_panel_keeps_keyboard_focus_after_redrawing() => OnSta(() =>
    {
        var panel = new CleanupPanel(Cleaner(), true);
        panel.Show();
        Press(Find<Button>(panel, Loc.F("cleanupRun", Cleanup.Bytes(1024))));
        Assert.Same(Find<Button>(panel, Loc.T("cleanupConfirm")), Keyboard.FocusedElement);

        var check = Find<CheckBox>(panel, null);
        Assert.True(check.Focus());
        Redraw(panel);
        var redrawn = Find<CheckBox>(panel, null);
        Assert.NotSame(check, redrawn);
        Assert.Same(redrawn, Keyboard.FocusedElement);
        panel.Close();
    });

    [Fact]
    public void Rigdeck_editor_keeps_keyboard_focus_on_the_moved_or_next_step() => OnSta(() =>
    {
        var editor = new RigdeckEditor(Scene(3));
        editor.Show();
        void Step(string pressed, string focused)
        {
            Press(Find<Button>(editor, pressed));
            Assert.Same(Find<Button>(editor, focused), Keyboard.FocusedElement);
        }
        Step(Loc.F("rigStepDownOf", 1), Loc.F("rigStepDownOf", 2));
        Step(Loc.F("rigStepDownOf", 2), Loc.F("rigStepUpOf", 3));
        Step(Loc.F("rigStepRemoveOf", 3), Loc.F("rigStepRemoveOf", 2));
        editor.Close();
    });

    [Fact]
    public void Rigdeck_editor_names_every_control_and_reaches_its_tools_by_keyboard() => OnSta(() =>
        Check(new RigdeckEditor(Scene(2))));

    [Fact]
    public void Program_picker_names_every_control_and_every_program() => OnSta(() =>
    {
        var picker = new ProgramPicker([new CatalogEntry("Calculadora", Catalog.Programs, null, () => new PinItem())]);
        Check(picker);
        var list = new ListBoxAutomationPeer((ListBox)picker.FindName("List"));
        Assert.Equal(["Calculadora"], list.GetChildren().Select(c => c.GetName()));
    });

    [Fact]
    public void Import_window_names_every_control() => OnSta(() =>
        Check(new ImportWindow(new Preset { Name = "Trabalho", Items = [new PinItem { Name = "Calc", Target = "calc.exe" }] })));

    static ConvertTarget Png => new("png", "png", [MediaKind.Image], []);

    static ConvertWidget Converting() => new("convert", new WidgetSpec { Kind = WidgetSpec.Convert });

    static UninstallWidget Uninstalling() => new("uninstall", new WidgetSpec { Kind = WidgetSpec.Uninstall });

    static CleanupWidget Cleaner()
    {
        var widget = new CleanupWidget("cleanup", new WidgetSpec { Kind = WidgetSpec.Cleanup });
        CleanupCategory[] categories = [new("temp", CleanupMethod.Delete, true, [@"C:\x"], 1024, 1, [])];
        typeof(CleanupWidget).GetProperty(nameof(CleanupWidget.Categories))!.SetValue(widget, categories);
        widget.Selected.Add("temp");
        Set(widget, "scannedAt", DateTime.Now);
        return widget;
    }

    static RigAction Scene(int steps) => new()
    {
        Name = "Teste",
        Steps = [.. Enumerable.Range(1, steps).Select(i => new RigStepSpec { Type = RigStep.Wait, Target = $"{i}" })]
    };

    static FieldInfo Field(object target, string name) => target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!;

    static List<T> Items<T>(object target, string name) => (List<T>)Field(target, name).GetValue(target)!;

    static void Set(object target, string name, object value) => Field(target, name).SetValue(target, value);

    static void Redraw(Window panel) => panel.GetType().GetMethod("Render", BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly, Type.EmptyTypes)!.Invoke(panel, null);

    static bool InsideButton(DependencyObject element)
    {
        for (var parent = VisualTreeHelper.GetParent(element); parent is not null; parent = VisualTreeHelper.GetParent(parent))
            if (parent is ButtonBase { Focusable: true }) return true;
        return false;
    }

    static T Find<T>(Window window, string? name) where T : UIElement
    {
        window.UpdateLayout();
        return Descendants(window).OfType<T>().First(e => name is null || AutomationProperties.GetName(e) == name);
    }

    static void Press(Button button)
    {
        Assert.True(button.Focus());
        button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
    }

    static FrameworkElement Lay(Window window)
    {
        var body = (FrameworkElement)window.Content;
        body.Measure(new Size(900, 1000));
        body.Arrange(new Rect(0, 0, 900, 1000));
        body.UpdateLayout();
        return body;
    }

    static void AssertLive(Window panel, string said)
    {
        Redraw(panel);
        var live = Assert.Single(Descendants(Lay(panel)).OfType<TextBlock>(), t => AutomationProperties.GetLiveSetting(t) != AutomationLiveSetting.Off);
        Assert.Equal(said, UIElementAutomationPeer.CreatePeerForElement(live).GetName());
    }

    static List<string> Check(Window window)
    {
        var names = new List<string>();
        var unnamed = new List<string>();
        foreach (var element in Descendants(Lay(window)))
        {
            if (element is not UIElement ui || element is ScrollViewer || element is ItemsControl && element is not Selector) continue;
            var clickable = ui is FrameworkElement { Cursor: var cursor } && cursor == Cursors.Hand;
            if (!ui.Focusable && (!clickable || InsideButton(ui))) continue;
            var name = UIElementAutomationPeer.CreatePeerForElement(ui)?.GetName() ?? "";
            if (!ui.Focusable || name.Count(char.IsLetter) < 2) unnamed.Add($"{element.GetType().Name} '{name}'");
            names.Add(name);
        }
        Assert.Empty(unnamed);
        return names;
    }

    static void OnSta(Action check)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                if (app.Resources.MergedDictionaries.Count == 0)
                    app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/WinDock;component/Themes/Theme.xaml") });
                check();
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
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var deeper in Descendants(child)) yield return deeper;
        }
    }
}
