using System.Buffers.Binary;
using System.Net;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;
using WinDock.Views;

namespace WinDock.Tests;

[Collection("Language")]
public class LocalServersTests
{
    const string Me = "S-1-test-usuario";
    const string Windows = @"C:\Windows";

    static Facts Program(string exe, string owner = Me, int session = 1, long started = 100) => new(exe, owner, session, started);

    static Server Listener(int port, int pid, bool owned = true, long started = 100, bool local = true) =>
        new(port, local, pid, "servidor", owned, started);

    static byte[] Table(bool ipv6, params (IPAddress Address, ushort Port, int Pid)[] rows)
    {
        var row = ipv6 ? 56 : 24;
        var bytes = new byte[4 + rows.Length * row];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, (uint)rows.Length);
        for (var i = 0; i < rows.Length; i++)
        {
            var at = 4 + i * row;
            var (address, port, pid) = rows[i];
            address.GetAddressBytes().CopyTo(bytes, at + (ipv6 ? 0 : 4));
            BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(at + (ipv6 ? 20 : 8)), port);
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(at + (ipv6 ? 52 : 20)), (uint)pid);
        }
        return bytes;
    }

    [Fact]
    public void Port_bytes_are_read_in_network_order_and_loopback_is_local()
    {
        var table = new byte[4 + 24];
        table[0] = 1;
        table[4 + 4] = 127;
        table[4 + 7] = 1;
        table[4 + 8] = 0x0B;
        table[4 + 9] = 0xB8;
        table[4 + 20] = 42;

        var row = Assert.Single(LocalServers.Parse(table, false));

        Assert.Equal(3000, row.Port);
        Assert.True(row.Local);
        Assert.Equal(42, row.Pid);
    }

    [Fact]
    public void Ipv6_rows_are_read_with_their_own_layout()
    {
        var table = Table(true, (IPAddress.IPv6Loopback, 5173, 77), (IPAddress.IPv6Any, 8080, 78));

        var rows = LocalServers.Parse(table, true);

        Assert.Equal(new[] { 5173, 8080 }, rows.Select(r => r.Port));
        Assert.Equal(new[] { 77, 78 }, rows.Select(r => r.Pid));
        Assert.Equal(new[] { true, false }, rows.Select(r => r.Local));
    }

    [Fact]
    public void Same_port_in_both_protocols_or_several_addresses_of_one_process_shows_once()
    {
        var endpoints = new[]
        {
            new Endpoint(3000, false, 7),
            new Endpoint(3000, false, 7),
            new Endpoint(3000, true, 7),
            new Endpoint(4000, false, 8)
        };

        var found = LocalServers.Merge(endpoints, pid => Program($@"C:\Projetos\app{pid}\servidor.exe"), Me, 1, Windows);

        Assert.Equal(new[] { 3000, 4000 }, found.Select(s => s.Port));
        Assert.False(found[0].Local);
        Assert.Equal("servidor", found[0].Name);
    }

    [Fact]
    public void Default_list_keeps_only_own_processes_from_port_1024_up()
    {
        var found = new[]
        {
            Listener(3000, 1),
            Listener(80, 2),
            Listener(3001, 3, owned: false),
            Listener(5173, 4)
        };

        Assert.Equal(new[] { 3000, 5173 }, LocalServers.Shown(found, false).Select(s => s.Port));
        Assert.Equal(new[] { 80, 3000, 3001, 5173 }, LocalServers.Shown(found, true).Select(s => s.Port));
    }

    [Fact]
    public void Process_in_windows_folder_or_of_other_user_or_session_is_not_owned()
    {
        var endpoints = new[] { new Endpoint(3000, true, 1), new Endpoint(3001, true, 2), new Endpoint(3002, true, 3), new Endpoint(3003, true, 4) };
        var facts = new Dictionary<int, Facts>
        {
            [1] = Program(@"C:\Projetos\app\node.exe"),
            [2] = Program(@"C:\Projetos\app\node.exe", owner: "S-1-outro"),
            [3] = Program(@"C:\Projetos\app\node.exe", session: 2),
            [4] = Program(@"C:\Windows\System32\svc.exe")
        };

        var found = LocalServers.Merge(endpoints, pid => facts.GetValueOrDefault(pid), Me, 1, Windows);

        Assert.Equal(new[] { true, false, false, false }, found.Select(s => s.Owned));
    }

    [Fact]
    public void Process_that_vanished_during_the_read_is_left_out_and_the_others_stay()
    {
        var endpoints = new[] { new Endpoint(3000, true, 1), new Endpoint(3001, true, 2) };

        var found = LocalServers.Merge(endpoints, pid => pid == 1 ? Program(@"C:\Projetos\app\node.exe") : null, Me, 1, Windows);

        Assert.Equal(new[] { 3000 }, found.Select(s => s.Port));
    }

    [Fact]
    public void Access_denied_keeps_the_port_as_a_pid_without_stop_and_a_vanished_process_is_dropped()
    {
        var endpoints = new[] { new Endpoint(3000, true, 4), new Endpoint(3001, true, 5) };

        var found = LocalServers.Merge(endpoints, pid => LocalServers.Unreadable(pid == 4 ? 5 : 87), Me, 1, Windows);

        var row = Assert.Single(found);
        Assert.Equal("PID 4", row.Name);
        Assert.False(LocalServers.CanStop(row, 1));
        Assert.Empty(LocalServers.Shown(found, false));
        Assert.Single(LocalServers.Shown(found, true));
    }

    [Fact]
    public void Default_list_leaves_out_installed_apps_but_keeps_runtimes()
    {
        var paths = new Dictionary<int, string>
        {
            [1] = @"C:\Program Files\nodejs\node.exe",
            [2] = @"C:\Program Files\Loja\loja.exe",
            [3] = @"D:\Jogos\steamapps\common\Jogo\jogo.exe",
            [4] = @"D:\Projetos\api\bin\api.exe",
            [5] = @"C:\Program Files\Python\python3.12.exe",
            [6] = @"C:\Program Files\Notas\nodetudo.exe"
        };
        var asked = new List<int>();
        var found = LocalServers.Merge(paths.Keys.Select(pid => new Endpoint(3000 + pid, true, pid)), pid => Program(paths[pid]), Me, 1, Windows,
            pid =>
            {
                asked.Add(pid);
                return null;
            }, [@"C:\Program Files"]);

        Assert.Equal(new[] { 1, 4, 5 }, LocalServers.Shown(found, false).Select(s => s.Pid));
        Assert.Equal(6, LocalServers.Shown(found, true).Count);
        Assert.Equal(new[] { 1, 5 }, asked);
    }

    [Fact]
    public void Project_folder_is_asked_only_for_own_processes_and_ignored_inside_windows()
    {
        var asked = new List<int>();
        var endpoints = new[] { new Endpoint(3000, true, 1), new Endpoint(3001, true, 2), new Endpoint(3002, true, 3) };

        var found = LocalServers.Merge(endpoints,
            pid => Program(@"C:\Projetos\bin\node.exe", owner: pid == 2 ? "S-1-outro" : Me), Me, 1, Windows,
            pid =>
            {
                asked.Add(pid);
                return pid == 1 ? @"C:\Projetos\loja" : @"C:\Windows\System32";
            });

        Assert.Equal(new[] { 1, 3 }, asked);
        Assert.Equal(new[] { @"C:\Projetos\loja", null, null }, found.Select(s => s.Folder));
        Assert.Equal("loja", found[0].FolderName);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Working_folder_is_followed_from_the_process_block(bool narrow)
    {
        var path = Encoding.Unicode.GetBytes(@"C:\Projetos\loja\");
        var text = new byte[narrow ? 8 : 16];
        BinaryPrimitives.WriteUInt16LittleEndian(text, (ushort)path.Length);
        text[narrow ? 5 : 9] = 0x30;
        var memory = new Dictionary<long, byte[]>
        {
            [0x1000 + (narrow ? 0x10 : 0x20)] = narrow ? [0, 0x20, 0, 0] : [0, 0x20, 0, 0, 0, 0, 0, 0],
            [0x2000 + (narrow ? 0x24 : 0x38)] = text,
            [0x3000] = path
        };

        Assert.Equal(@"C:\Projetos\loja", LocalServers.Folder(0x1000, narrow, (at, _) => memory.GetValueOrDefault(at)));
        Assert.Null(LocalServers.Folder(0x1000, narrow, (_, _) => null));
    }

    [Fact]
    public void Working_folder_of_the_test_process_itself_is_read_without_admin()
    {
        Assert.Equal(Environment.CurrentDirectory.TrimEnd('\\'), LocalServers.ReadWorkingFolder(Environment.ProcessId), ignoreCase: true);
    }

    [Fact]
    public void Empty_list_shows_nothing()
    {
        Assert.Empty(LocalServers.Shown([], false));
    }

    [Fact]
    public void Stop_refuses_a_process_that_is_not_ours_and_never_kills_itself()
    {
        var killed = new List<int>();

        Assert.Equal(StopResult.Refused, LocalServers.Stop(Listener(80, 9, owned: false), [Listener(80, 9, owned: false)], killed.Add, 1));
        Assert.Equal(StopResult.Refused, LocalServers.Stop(Listener(3000, 1), [Listener(3000, 1)], killed.Add, 1));
        Assert.Empty(killed);
    }

    [Fact]
    public void Stop_does_not_kill_a_reused_pid_with_another_start_time()
    {
        var killed = new List<int>();
        var fresh = new[] { Listener(3000, 5, started: 999) };

        var result = LocalServers.Stop(Listener(3000, 5, started: 100), fresh, killed.Add, 1);

        Assert.Equal(StopResult.Changed, result);
        Assert.Empty(killed);
    }

    [Fact]
    public void Stop_reports_a_process_that_already_closed_without_killing_anything()
    {
        var killed = new List<int>();

        var result = LocalServers.Stop(Listener(3000, 5), [], killed.Add, 1);

        Assert.Equal(StopResult.Changed, result);
        Assert.Empty(killed);
    }

    [Fact]
    public void Stop_kills_only_the_confirmed_process_once()
    {
        var killed = new List<int>();

        var result = LocalServers.Stop(Listener(3000, 5), [Listener(3000, 5)], killed.Add, 1);

        Assert.Equal(StopResult.Stopped, result);
        Assert.Equal(new[] { 5 }, killed);
    }

    [Fact]
    public void Stop_reports_failure_when_the_system_refuses_the_kill()
    {
        var result = LocalServers.Stop(Listener(3000, 5), [Listener(3000, 5)], _ => throw new InvalidOperationException(), 1);

        Assert.Equal(StopResult.Failed, result);
    }

    [Fact]
    public void Address_points_to_localhost_on_the_port()
    {
        Assert.Equal("http://localhost:3000", LocalServers.Address(3000));
    }

    sealed class Docks
    {
        public List<Server> Listening = [];
        public readonly List<int> Killed = [];
        public int Reads;
        public bool Busy;
        public TaskCompletionSource<IReadOnlyList<Server>>? Pending;
        public readonly ServerScan Scan;
        readonly ServerActions actions;

        public Docks()
        {
            actions = new ServerActions(Read, Killed.Add, _ => { }, _ => !Busy);
            Scan = new ServerScan(Read);
        }

        Task<IReadOnlyList<Server>> Read()
        {
            Reads++;
            return Pending?.Task ?? Task.FromResult<IReadOnlyList<Server>>([.. Listening]);
        }

        public ServersWidget Widget(string key, List<string>? alerts = null)
        {
            var widget = new ServersWidget(key, new WidgetSpec { Kind = WidgetSpec.Servers }, actions, Scan);
            widget.Alert += text => alerts?.Add(text);
            return widget;
        }
    }

    [Fact]
    public async Task Two_docks_share_one_pending_read_and_both_are_updated_when_it_ends()
    {
        var docks = new Docks { Pending = new() };
        var first = docks.Widget("a");
        var second = docks.Widget("b");
        var woke = new List<string>();
        first.Woke += w => woke.Add(w.Key);
        second.Woke += w => woke.Add(w.Key);
        var now = DateTime.Now;

        first.Tick(now);
        second.Tick(now);

        Assert.Equal(1, docks.Reads);
        Assert.Equal(now.AddSeconds(1), second.Due(now));

        var reading = docks.Scan.Run(now);
        docks.Pending.SetResult([Listener(3000, 1)]);
        await reading;

        Assert.False(docks.Scan.Busy);
        Assert.Equal(new[] { "a", "b" }, woke);
        foreach (var widget in new[] { first, second })
        {
            Assert.Equal("3000 · servidor", widget.Tip);
            Assert.Equal(now.AddSeconds(30), widget.Due(now));
        }
    }

    [Fact]
    public void A_busy_clipboard_is_said_instead_of_a_false_copied()
    {
        var docks = new Docks { Listening = [Listener(3000, 1)] };
        var widget = docks.Widget("a");
        var said = new List<string>();
        widget.Confirmed += said.Add;
        widget.Copy(Listener(3000, 1));
        docks.Busy = true;
        widget.Copy(Listener(3000, 1));
        Assert.Equal(new[] { Loc.T("serversCopied"), Loc.T("colorCopyBusy") }, said);
    }

    [Fact]
    public async Task Came_back_is_said_only_for_another_process_on_the_port()
    {
        var docks = new Docks { Listening = [Listener(3000, 5)] };
        var alerts = new List<string>();
        var widget = docks.Widget("a", alerts);
        widget.Reread();

        await widget.Stop(Listener(3000, 5));
        widget.Reread();

        Assert.Equal(new[] { 5 }, docks.Killed);
        Assert.Equal(new[] { Loc.F("serversStopped", "servidor") }, alerts);

        docks.Listening = [Listener(3000, 6, started: 200)];
        widget.Reread();

        Assert.Equal(new[] { Loc.F("serversStopped", "servidor"), Loc.F("serversRestarted", "servidor") }, alerts);
    }

    [Fact]
    public void Panel_offers_stop_only_for_own_processes_and_keeps_its_buttons_between_reads()
    {
        var own = Listener(3000, 1) with { Folder = @"C:\Projetos\loja" };
        var docks = new Docks { Listening = [own, Listener(3001, 2, owned: false), Listener(3002, Environment.ProcessId)] };
        var widget = docks.Widget("a");
        widget.Reread();
        Sta(() =>
        {
            var panel = new ServersPanel(widget, true);
            var all = Assert.Single(Within<CheckBox>(panel.Content));
            Assert.Equal(Loc.T("serversAll"), AutomationProperties.GetName(all));
            Assert.False(all.IsChecked);
            all.IsChecked = true;
            all.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Assert.True(widget.ShowAll);

            Assert.Equal(3, Within<Button>(panel.Content).Count(b => AutomationProperties.GetName(b) == Loc.T("serversCopy")));
            var stop = Assert.Single(Within<Button>(panel.Content), b => AutomationProperties.GetName(b) == Loc.T("serversStop"));
            Assert.Contains(Within<TextBlock>(panel.Content), t => t.Text == "loja");
            Assert.Contains(Within<Border>(panel.Content), b => Equals(b.ToolTip, own.Folder));

            stop.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Assert.Equal(Loc.F("serversConfirm", "servidor"), AutomationProperties.GetName(stop));
            widget.Reread();
            Assert.Contains(stop, Within<Button>(panel.Content));
            Assert.Empty(docks.Killed);

            stop.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Assert.Equal(new[] { 1 }, docks.Killed);
            panel.Close();
        });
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

    static IEnumerable<T> Within<T>(object root) where T : DependencyObject
    {
        foreach (var child in LogicalTreeHelper.GetChildren((DependencyObject)root).OfType<DependencyObject>())
        {
            if (child is T match) yield return match;
            foreach (var inner in Within<T>(child)) yield return inner;
        }
    }
}
