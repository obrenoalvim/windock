using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

[Collection("Language")]
public sealed class ScreenshotsTests : IDisposable
{
    const string Png = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==";
    static readonly DateTime Base = new(2026, 12, 1, 10, 0, 0);

    readonly string dir = Path.Combine(Path.GetTempPath(), "windock-shots-" + Guid.NewGuid().ToString("N"));

    public ScreenshotsTests() => Directory.CreateDirectory(dir);

    public void Dispose() => Directory.Delete(dir, true);

    string Write(string name, DateTime when, byte[]? bytes = null)
    {
        var path = Path.Combine(dir, name);
        File.WriteAllBytes(path, bytes ?? Convert.FromBase64String(Png));
        File.SetLastWriteTime(path, when);
        return path;
    }

    [Fact]
    public void The_newest_twelve_images_come_first_and_other_files_stay_out()
    {
        for (var i = 1; i <= 13; i++) Write($"captura{i:00}.png", Base.AddMinutes(i));
        Write("CAIXA.JPG", Base.AddMinutes(20));
        Write("nota.txt", Base.AddDays(1));
        Write("animacao.gif", Base.AddDays(1));

        var expected = new[] { "CAIXA.JPG" }.Concat(Enumerable.Range(3, 11).Reverse().Select(i => $"captura{i:00}.png"));
        Assert.Equal(expected, Screenshots.Recent(dir).Select(p => Path.GetFileName(p)));
    }

    [Fact]
    public void A_missing_folder_is_an_empty_list() =>
        Assert.Empty(Screenshots.Recent(Path.Combine(dir, "nao-existe")));

    [Fact]
    public void Broken_and_cut_images_stay_out_and_a_read_image_does_not_lock_its_file()
    {
        var good = Write("ok.png", Base);
        var broken = Write("ruim.png", Base.AddMinutes(1), [1, 2, 3, 4, 5]);
        var cut = Write("meio.png", Base.AddMinutes(2), Convert.FromBase64String(Png)[..20]);

        Assert.Null(Screenshots.Load(broken));
        Assert.Null(Screenshots.Load(cut));
        Assert.Equal("ok.png", Path.GetFileName(Assert.Single(Screenshots.Thumbnails(dir)).Path));

        File.Delete(good);
        Assert.False(File.Exists(good));
    }

    [Fact]
    public void The_real_folder_is_a_full_path_even_when_it_does_not_exist() =>
        Assert.True(Path.IsPathFullyQualified(Screenshots.Folder()));

    [Fact]
    public void The_tile_only_shows_its_icon_and_never_watches_the_folder()
    {
        var shots = new ShotsWidget("shots", new WidgetSpec { Kind = WidgetSpec.Shots });
        shots.Tick(Base);
        Assert.Equal(Loc.T("widget_shots"), shots.Tip);
        Assert.Equal(DateTime.MaxValue, shots.Due(Base));
    }

    [Fact]
    public void Shots_panel_lists_each_readable_image_once_with_a_narrator_name()
    {
        Exception? failure = null;
        var names = new List<string>();
        var thread = new Thread(() =>
        {
            try
            {
                Host();
                Write("ok.png", Base);
                Write("ruim.png", Base.AddMinutes(1), [1, 2, 3]);
                var panel = new WinDock.Views.ShotsPanel(new ShotsWidget("shots", new WidgetSpec { Kind = WidgetSpec.Shots }), dir, true);
                Settle(panel.Loading);
                ((FrameworkElement)panel.Content).Measure(new Size(600, 2000));
                names = Descendants((DependencyObject)panel.Content).OfType<Button>().Select(b => AutomationProperties.GetName(b)).ToList();
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
        Assert.Equal(Loc.F("shotName", Base.ToString("dd/MM HH:mm", Loc.Instance.Culture)), Assert.Single(names));
    }

    [Fact]
    public void Shots_panel_says_how_to_take_a_capture_when_the_folder_is_empty()
    {
        Exception? failure = null;
        var said = false;
        var thread = new Thread(() =>
        {
            try
            {
                Host();
                var panel = new WinDock.Views.ShotsPanel(new ShotsWidget("shots", new WidgetSpec { Kind = WidgetSpec.Shots }), dir, true);
                Settle(panel.Loading);
                ((FrameworkElement)panel.Content).Measure(new Size(600, 2000));
                said =Descendants((DependencyObject)panel.Content).OfType<TextBlock>()
                    .Any(t => t.Text == Loc.T("shotsEmpty") && t.Visibility == Visibility.Visible);
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
        Assert.True(said);
    }

    static void Host()
    {
        var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        if (app.Resources.MergedDictionaries.Count == 0)
            app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/WinDock;component/Themes/Theme.xaml") });
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
    }

    static void Settle(Task task)
    {
        var dispatcher = Dispatcher.CurrentDispatcher;
        var frame = new DispatcherFrame();
        task.ContinueWith(_ => dispatcher.BeginInvoke(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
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
