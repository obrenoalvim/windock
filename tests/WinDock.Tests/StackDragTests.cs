using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using WinDock.Services;
using WinDock.Views;

namespace WinDock.Tests;

[Collection("Language")]
public class StackDragTests
{
    const int VkLButton = 1;

    [DllImport("user32.dll")]
    static extern bool GetKeyboardState(byte[] state);

    [DllImport("user32.dll")]
    static extern bool SetKeyboardState(byte[] state);

    [Fact]
    public void Moving_a_pressed_file_past_the_threshold_starts_one_drag()
    {
        var (file, drags) = Drag(60);
        Assert.Equal(new[] { file }, drags);
    }

    [Fact]
    public void A_move_under_six_points_does_not_start_a_drag()
    {
        var (_, drags) = Drag(5);
        Assert.Empty(drags);
    }

    static (string File, List<string> Drags) Drag(double move)
    {
        var root = Path.Combine(Path.GetTempPath(), "windock-drag-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var file = Path.Combine(root, "relatorio.txt");
            File.WriteAllText(file, "x");
            List<string> drags = [];
            Sta(() =>
            {
                var before = new byte[256];
                GetKeyboardState(before);
                var keys = (byte[])before.Clone();
                keys[VkLButton] = 0x80;
                var pointer = new Point(10, 10);
                var window = new StackWindow(root, true) { ShowActivated = false, Left = -4000 };
                window.StartDrag = (_, path) => drags.Add(path);
                window.PointerPosition = (_, _) => pointer;
                try
                {
                    window.Show();
                    window.UpdateLayout();
                    var button = Descendants(window).OfType<Button>().Single(b => AutomationProperties.GetName(b) == Loc.F("openOf", "relatorio.txt"));
                    button.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.PreviewMouseLeftButtonDownEvent });
                    Assert.True(button.CaptureMouse());
                    SetKeyboardState(keys);
                    Assert.Equal(MouseButtonState.Pressed, Mouse.PrimaryDevice.LeftButton);
                    pointer.X += move;
                    button.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.PreviewMouseMoveEvent });
                    button.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseMoveEvent });
                }
                finally
                {
                    window.Close();
                    SetKeyboardState(before);
                }
            });
            return (file, drags);
        }
        finally
        {
            Directory.Delete(root, true);
        }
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
}
