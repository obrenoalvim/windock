using System.Drawing;
using System.Windows;
using WinDock.ViewModels;
using Forms = System.Windows.Forms;

namespace WinDock.Services;

public sealed class TrayService : IDisposable
{
    readonly MainViewModel vm;
    readonly Action open;
    readonly Action welcome;
    readonly DockViewModel dock;
    readonly Forms.NotifyIcon icon;
    Forms.ContextMenuStrip? contextMenu;

    public TrayService(MainViewModel vm, Action open, Action toggle, DockViewModel dock, Action welcome)
    {
        this.vm = vm;
        this.open = open;
        this.welcome = welcome;
        this.dock = dock;

        using var stream = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/app.ico")).Stream;
        icon = new Forms.NotifyIcon
        {
            Icon = new Icon(stream),
            Text = "WinDock",
            Visible = true
        };
        icon.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) toggle(); };
        icon.MouseDown += (_, e) =>
        {
            if (e.Button != Forms.MouseButtons.Right) return;
            icon.ContextMenuStrip = contextMenu ??= new Forms.ContextMenuStrip();
            Rebuild();
        };

        var shown = "";
        vm.Notice += text => icon.ShowBalloonTip(2500, "WinDock", shown = text, Forms.ToolTipIcon.None);
        icon.BalloonTipClicked += (_, _) =>
        {
            if (shown == Loc.T("powerWarn")) Power.Shared.Cancel();
            else if (shown == ErrorLog.Notice) Launcher.Reveal(ErrorLog.FilePath);
        };
    }

    void Rebuild()
    {
        var menu = contextMenu!.Items;
        var old = menu.Cast<Forms.ToolStripItem>().ToArray();
        menu.Clear();
        foreach (var item in old) item.Dispose();
        if (vm.Dock.NewVersion is { } version)
        {
            menu.Add(Loc.F("updateDownload", version), null, (_, _) => Launcher.OpenFile(Updates.Page));
            menu.Add(new Forms.ToolStripSeparator());
        }
        menu.Add(Loc.T("trayOpen"), null, (_, _) => open());
        menu.Add(new Forms.ToolStripSeparator());

        foreach (var p in vm.Presets)
        {
            var preset = p;
            menu.Add(new Forms.ToolStripMenuItem($"{p.Glyph}  {p.Model.Name}", null, async (_, _) => await vm.ApplyAsync(preset, auto: false))
            {
                Checked = p.IsActive
            });
        }

        menu.Add(new Forms.ToolStripSeparator());
        menu.Add(new Forms.ToolStripMenuItem(Loc.T("showDock"), null, (_, _) => vm.Dock.Enabled = !vm.Dock.Enabled) { Checked = vm.Dock.Enabled });
        menu.Add(new Forms.ToolStripMenuItem(Loc.T("replaceTaskbar"), null, (_, _) => vm.Dock.ReplaceTaskbar = !vm.Dock.ReplaceTaskbar)
        {
            Checked = vm.Dock.ReplaceTaskbar,
            Enabled = vm.Dock.Enabled
        });
        if (dock.Tracker.HiddenHandles.Any())
            menu.Add(Loc.T("showAllWindows"), null, (_, _) =>
            {
                dock.Tracker.ShowAll();
                dock.Shell.SetHiddenWindows([]);
            });
        menu.Add(new Forms.ToolStripSeparator());
        menu.Add(new Forms.ToolStripMenuItem(Loc.T("trayAuto"), null, (_, _) => vm.AutoSwitch = !vm.AutoSwitch) { Checked = vm.AutoSwitch });
        menu.Add(new Forms.ToolStripMenuItem(Loc.T("trayNotify"), null, (_, _) => vm.NotifySwitch = !vm.NotifySwitch) { Checked = vm.NotifySwitch });
        menu.Add(new Forms.ToolStripMenuItem(Loc.T("trayStartup"), null, (_, _) => vm.Dock.StartWithWindows = !vm.Dock.StartWithWindows) { Checked = vm.Dock.StartWithWindows });
        var language = new Forms.ToolStripMenuItem(Loc.T("trayLanguage"));
        language.DropDownItems.Add(new Forms.ToolStripMenuItem("English", null, (_, _) => vm.SetLanguage(Loc.English)) { Checked = Loc.Instance.Language == Loc.English });
        language.DropDownItems.Add(new Forms.ToolStripMenuItem("Português", null, (_, _) => vm.SetLanguage(Loc.Portuguese)) { Checked = Loc.Instance.Language == Loc.Portuguese });
        menu.Add(language);
        menu.Add(new Forms.ToolStripSeparator());
        menu.Add(Loc.T("welcomeTour"), null, (_, _) => welcome());
        menu.Add(Loc.T("reportProblem"), null, (_, _) => ProblemReport.Open(vm.Dock.ReplaceTaskbar));
        if (ErrorLog.Exists) menu.Add(Loc.T("showErrorLog"), null, (_, _) => Launcher.Reveal(ErrorLog.FilePath));
        menu.Add(new Forms.ToolStripSeparator());
        menu.Add(Loc.T("trayExit"), null, (_, _) => Application.Current.Shutdown());
    }

    public void Dispose()
    {
        icon.Visible = false;
        icon.Dispose();
        contextMenu?.Dispose();
    }
}
