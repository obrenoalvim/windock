using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

[Collection("Language")]
public class SafeFileTests
{
    static readonly DateTime Day = new(2001, 6, 15);
    const string Good = "{\"Id\":\"x\",\"Name\":\"Ok\"}";

    static string Sandbox()
    {
        var dir = Path.Combine(Settings.Dir, "safe-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    static string DayDir(DateTime day) => Path.Combine(Settings.Dir, "backups", day.ToString("yyyy-MM-dd"));

    static string CopyOf(string path, DateTime day) => Path.Combine(DayDir(day), Path.GetRelativePath(Settings.Dir, path));

    [Fact]
    public void Write_replaces_content_and_leaves_no_temporary_file()
    {
        var dir = Sandbox();
        var path = Path.Combine(dir, "a.json");
        SafeFile.Write(path, "one");
        SafeFile.Write(path, "two");
        Assert.Equal("two", File.ReadAllText(path));
        Assert.Empty(Directory.GetFiles(dir, "*.tmp"));
    }

    [Fact]
    public void Failed_write_keeps_original_and_removes_temporary_file()
    {
        var dir = Sandbox();
        var path = Path.Combine(dir, "a.json");
        File.WriteAllText(path, Good);
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.ThrowsAny<Exception>(() => SafeFile.Write(path, "{}"));
        Assert.Equal(Good, File.ReadAllText(path));
        Assert.Empty(Directory.GetFiles(dir, "*.tmp"));
    }

    [Fact]
    public void Deleting_an_environment_keeps_it_when_its_backup_cannot_be_made()
    {
        var file = Path.Combine(Sandbox(), "a.json");
        File.WriteAllText(file, Good);
        var blocker = Path.Combine(Settings.Dir, "backups", DateTime.Today.ToString("yyyy-MM-dd"), Path.GetFileName(Path.GetDirectoryName(file)!));
        Directory.CreateDirectory(Path.GetDirectoryName(blocker)!);
        File.WriteAllText(blocker, "bloqueio");
        try
        {
            var vm = new MainViewModel(new PresetStore(), new TaskbarService(), new Settings());
            vm.Presets.Add(new PresetViewModel(new Preset { Name = "Kept", FilePath = file }, 1, _ => { }));
            var notices = new List<string>();
            vm.Notice += notices.Add;

            vm.DeleteCommand.Execute(vm.Presets[0]);

            Assert.Equal(Good, File.ReadAllText(file));
            Assert.Single(vm.Presets);
            Assert.False(vm.CanUndoDelete);
            Assert.Contains("Kept", Assert.Single(notices));
        }
        finally { File.Delete(blocker); }
    }

    [Fact]
    public void Failing_to_prune_old_backups_does_not_fail_the_new_one()
    {
        var path = Path.Combine(Sandbox(), "a.json");
        File.WriteAllText(path, Good);
        var old = Enumerable.Range(0, 15).Select(i => DayDir(new DateTime(1900, 1, 1).AddDays(i))).ToList();
        foreach (var dir in old) Directory.CreateDirectory(dir);
        try
        {
            using (new FileStream(Path.Combine(old[0], "locked"), FileMode.Create, FileAccess.Write, FileShare.None))
                Assert.True(SafeFile.Backup(path, Day));
            Assert.Equal(Good, File.ReadAllText(CopyOf(path, Day)));
        }
        finally
        {
            foreach (var dir in old.Where(Directory.Exists)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Backup_copies_only_the_first_write_of_the_day()
    {
        var path = Path.Combine(Sandbox(), "a.json");
        File.WriteAllText(path, "{\"v\":1}");
        SafeFile.Backup(path, Day);
        File.WriteAllText(path, "{\"v\":2}");
        SafeFile.Backup(path, Day);
        Assert.Equal("{\"v\":1}", File.ReadAllText(CopyOf(path, Day)));
    }

    [Fact]
    public void Backup_ignores_invalid_json()
    {
        var path = Path.Combine(Sandbox(), "a.json");
        File.WriteAllText(path, "{ quebrado");
        SafeFile.Backup(path, Day);
        Assert.False(File.Exists(CopyOf(path, Day)));
    }

    [Fact]
    public void Backup_keeps_fourteen_newest_day_folders_and_other_folders()
    {
        var path = Path.Combine(Sandbox(), "a.json");
        File.WriteAllText(path, Good);
        var foreign = Path.Combine(Settings.Dir, "backups", "manual");
        Directory.CreateDirectory(foreign);
        var first = new DateTime(2001, 1, 1);
        for (var i = 0; i < 16; i++) SafeFile.Backup(path, first.AddDays(i));
        Assert.False(Directory.Exists(DayDir(first)));
        Assert.True(Directory.Exists(DayDir(first.AddDays(15))));
        Assert.True(Directory.Exists(foreign));
    }

    [Fact]
    public void Recover_returns_newest_valid_copy()
    {
        var path = Path.Combine(Sandbox(), "a.json");
        File.WriteAllText(path, "{\"v\":1}");
        SafeFile.Backup(path, Day.AddDays(-2));
        File.WriteAllText(path, "{\"v\":2}");
        SafeFile.Backup(path, Day.AddDays(-1));
        Directory.CreateDirectory(Path.GetDirectoryName(CopyOf(path, Day))!);
        File.WriteAllText(CopyOf(path, Day), "{x");
        Assert.Equal("{\"v\":2}", SafeFile.Recover(path));
    }

    [Fact]
    public void Recover_without_copy_returns_null()
    {
        Assert.Null(SafeFile.Recover(Path.Combine(Sandbox(), "a.json")));
    }

    [Fact]
    public void Broken_settings_come_back_from_copy()
    {
        Directory.CreateDirectory(Settings.Dir);
        var file = Path.Combine(Settings.Dir, "settings.json");
        var newest = new DateTime(2099, 1, 1);
        try
        {
            File.WriteAllText(file, "{\"Language\":\"pt\"}");
            SafeFile.Backup(file, newest);
            File.WriteAllText(file, "{\"Language\":");
            Assert.Equal("pt", Settings.Load().Language);
            Assert.Equal("pt", Settings.Parse(File.ReadAllText(file)).Language);
            Assert.Equal("{\"Language\":", File.ReadAllText(file + ".bad"));
        }
        finally
        {
            File.Delete(file);
            File.Delete(file + ".bad");
            Directory.Delete(DayDir(newest), true);
        }
    }

    [Fact]
    public void Broken_preset_comes_back_from_copy()
    {
        var store = new PresetStore();
        Directory.CreateDirectory(store.Dir);
        var path = Path.Combine(store.Dir, $"zz-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, Good);
            SafeFile.Backup(path, Day);
            File.WriteAllText(path, "{\"Id\":");
            Assert.Contains(store.Load(), p => p.Name == "Ok");
            Assert.Equal(Good, File.ReadAllText(path));
            Assert.Equal("{\"Id\":", File.ReadAllText(path + ".bad"));
        }
        finally
        {
            File.Delete(path);
            File.Delete(path + ".bad");
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Failed_repair_still_uses_copy_and_keeps_broken_file(bool readOnly)
    {
        var store = new PresetStore();
        Directory.CreateDirectory(store.Dir);
        var path = Path.Combine(store.Dir, $"zz-{Guid.NewGuid():N}.json");
        var bad = path + ".bad";
        try
        {
            File.WriteAllText(path, Good);
            SafeFile.Backup(path, Day);
            File.WriteAllText(path, "{\"Id\":");
            File.WriteAllText(bad, "old");
            if (readOnly) File.SetAttributes(bad, FileAttributes.ReadOnly);
            using (readOnly ? null : new FileStream(bad, FileMode.Open, FileAccess.Read, FileShare.None))
                Assert.Contains(store.Load(), p => p.FilePath == path && p.Name == "Ok");
            Assert.Equal("{\"Id\":", File.ReadAllText(path));
        }
        finally
        {
            File.SetAttributes(bad, FileAttributes.Normal);
            File.Delete(bad);
            File.Delete(path);
        }
    }

    [Fact]
    public void Locked_preset_is_not_moved_or_rewritten()
    {
        var store = new PresetStore();
        Directory.CreateDirectory(store.Dir);
        var path = Path.Combine(store.Dir, $"zz-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, Good);
            using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
                Assert.DoesNotContain(store.Load(), p => p.FilePath == path);
            Assert.Equal(Good, File.ReadAllText(path));
            Assert.False(File.Exists(path + ".bad"));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Deleted_preset_leaves_a_copy_of_the_day()
    {
        var store = new PresetStore();
        Directory.CreateDirectory(store.Dir);
        var path = Path.Combine(store.Dir, $"zz-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, Good);
        store.Delete(new Preset { FilePath = path });
        Assert.False(File.Exists(path));
        Assert.Equal(Good, File.ReadAllText(CopyOf(path, DateTime.Today)));
    }

    const string Day1 = "1999-03-10";
    const string Day2 = "1999-03-11";
    const string Now = "{\"Id\":\"x\",\"Name\":\"Now\"}";

    static string Live(string name) => Path.Combine(Settings.Dir, name);

    static string Copy(string day, string name) => Path.Combine(Settings.Dir, "backups", day, name);

    static void Put(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    static void CleanRestore()
    {
        foreach (var day in new[] { Day1, Day2, "before-restore", "during-undo" })
        {
            var dir = Path.Combine(Settings.Dir, "backups", day);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
        Directory.CreateDirectory(Live("presets"));
        File.Delete(Live("settings.json"));
        foreach (var name in new[] { "zz-r-a.json", "zz-r-b.json", "zz-r-c.json" }) File.Delete(Live(Path.Combine("presets", name)));
    }

    [Fact]
    public void Days_lists_newest_first_with_valid_environment_count()
    {
        CleanRestore();
        try
        {
            Put(Copy(Day1, "settings.json"), Good);
            Put(Copy(Day1, "presets/zz-r-a.json"), Good);
            Put(Copy(Day1, "presets/zz-r-b.json"), "{x");
            Put(Copy(Day2, "presets/zz-r-a.json"), Good);
            Assert.Equal(
                new[] { new RestorePoint(Day2, 1), new RestorePoint(Day1, 1) },
                SafeFile.Days().Where(d => d.Day is Day1 or Day2).ToArray());
        }
        finally { CleanRestore(); }
    }

    [Fact]
    public void Restore_brings_back_settings_and_presets_of_the_day_and_keeps_the_rest()
    {
        CleanRestore();
        try
        {
            Put(Copy(Day1, "settings.json"), "{\"Language\":\"pt\"}");
            Put(Copy(Day1, "presets/zz-r-a.json"), Good);
            Put(Live("presets/zz-r-a.json"), Now);
            Put(Live("presets/zz-r-c.json"), Now);
            Assert.True(SafeFile.Restore(Day1));
            Assert.Equal("{\"Language\":\"pt\"}", File.ReadAllText(Live("settings.json")));
            Assert.Equal(Good, File.ReadAllText(Live("presets/zz-r-a.json")));
            Assert.Equal(Now, File.ReadAllText(Live("presets/zz-r-c.json")));
        }
        finally { CleanRestore(); }
    }

    [Fact]
    public void Invalid_copy_is_skipped_and_the_live_file_stays()
    {
        CleanRestore();
        try
        {
            Put(Copy(Day1, "presets/zz-r-a.json"), Good);
            Put(Copy(Day1, "presets/zz-r-b.json"), "{x");
            Put(Live("presets/zz-r-a.json"), Now);
            Put(Live("presets/zz-r-b.json"), Now);
            Assert.True(SafeFile.Restore(Day1));
            Assert.Equal(Good, File.ReadAllText(Live("presets/zz-r-a.json")));
            Assert.Equal(Now, File.ReadAllText(Live("presets/zz-r-b.json")));
        }
        finally { CleanRestore(); }
    }

    [Fact]
    public void Day_without_a_valid_copy_changes_nothing()
    {
        CleanRestore();
        try
        {
            Put(Copy(Day1, "presets/zz-r-a.json"), "{x");
            Put(Live("presets/zz-r-a.json"), Now);
            Assert.False(SafeFile.Restore(Day1));
            Assert.Equal(Now, File.ReadAllText(Live("presets/zz-r-a.json")));
            Assert.False(Directory.Exists(Path.Combine(Settings.Dir, "backups", "before-restore")));
        }
        finally { CleanRestore(); }
    }

    [Fact]
    public void Day_with_valid_settings_and_no_valid_environment_changes_nothing()
    {
        CleanRestore();
        try
        {
            Put(Copy(Day1, "settings.json"), Good);
            Put(Copy(Day1, "presets/zz-r-a.json"), "{x");
            Put(Live("settings.json"), Now);
            Assert.False(SafeFile.Restore(Day1));
            Assert.Equal(Now, File.ReadAllText(Live("settings.json")));
            Assert.False(SafeFile.CanUndo);
        }
        finally { CleanRestore(); }
    }

    [Fact]
    public void Failed_undo_keeps_the_original_state_to_try_again()
    {
        CleanRestore();
        try
        {
            Put(Copy(Day1, "presets/zz-r-a.json"), Good);
            Put(Copy(Day1, "presets/zz-r-b.json"), Good);
            Put(Live("presets/zz-r-a.json"), Now);
            Put(Live("presets/zz-r-b.json"), Now);
            Assert.True(SafeFile.Restore(Day1));
            using (new FileStream(Live("presets/zz-r-b.json"), FileMode.Open, FileAccess.Read, FileShare.Read))
                Assert.ThrowsAny<Exception>(() => { SafeFile.UndoRestore(); });
            Assert.Equal(Good, File.ReadAllText(Live("presets/zz-r-a.json")));
            Assert.Equal(Good, File.ReadAllText(Live("presets/zz-r-b.json")));
            Assert.True(SafeFile.UndoRestore());
            Assert.Equal(Now, File.ReadAllText(Live("presets/zz-r-a.json")));
            Assert.Equal(Now, File.ReadAllText(Live("presets/zz-r-b.json")));
        }
        finally { CleanRestore(); }
    }

    [Fact]
    public void Pending_edits_are_saved_before_the_restore_and_nothing_is_saved_after_it()
    {
        CleanRestore();
        try
        {
            var store = new PresetStore();
            var preset = new Preset { Id = "x", Name = "Pending", FilePath = Live(Path.Combine("presets", "zz-r-a.json")) };
            Put(Copy(Day1, "settings.json"), Good);
            Put(Copy(Day1, "presets/zz-r-a.json"), Good);
            Put(preset.FilePath, Now);
            var vm = new MainViewModel(store, new TaskbarService(), new Settings());
            vm.Flushing += () => store.Save(preset);
            vm.RefreshCopies();
            var choice = vm.Copies.Single(c => c.Day == Day1);
            var said = "";
            vm.Notice += text => said = text;
            vm.RestoreCopyCommand.Execute(choice);
            vm.RestoreCopyCommand.Execute(choice);
            Assert.Equal(Loc.F("copyRestored", choice.Title), said);

            vm.Settings.Save();
            store.Save(preset);
            store.Delete(preset);
            Assert.Equal(Good, File.ReadAllText(Live("settings.json")));
            Assert.Equal(Good, File.ReadAllText(preset.FilePath));
            Assert.Contains("Pending", File.ReadAllText(Copy("before-restore", "presets/zz-r-a.json")));
        }
        finally { CleanRestore(); }
    }

    [Fact]
    public void Chosen_day_survives_the_cleanup_triggered_by_pending_saves()
    {
        CleanRestore();
        var newer = Enumerable.Range(0, 14).Select(i => new DateTime(2098, 1, 1).AddDays(i)).ToList();
        try
        {
            Put(Copy(Day1, "presets/zz-r-a.json"), Good);
            Put(Live("presets/zz-r-a.json"), Now);
            Assert.True(SafeFile.Restore(Day1, () => newer.ForEach(day => SafeFile.Backup(Live("presets/zz-r-a.json"), day))));
            Assert.False(File.Exists(Copy(Day1, "presets/zz-r-a.json")));
            Assert.Equal(Good, File.ReadAllText(Live("presets/zz-r-a.json")));
        }
        finally
        {
            CleanRestore();
            foreach (var day in newer.Where(d => Directory.Exists(DayDir(d)))) Directory.Delete(DayDir(day), true);
        }
    }

    [Fact]
    public void Failed_write_puts_back_what_was_already_restored()
    {
        CleanRestore();
        try
        {
            Put(Copy(Day1, "presets/zz-r-a.json"), Good);
            Put(Copy(Day1, "presets/zz-r-b.json"), Good);
            Put(Live("presets/zz-r-a.json"), Now);
            Put(Live("presets/zz-r-b.json"), Now);
            using (new FileStream(Live("presets/zz-r-b.json"), FileMode.Open, FileAccess.Read, FileShare.Read))
                Assert.ThrowsAny<Exception>(() => { SafeFile.Restore(Day1); });
            Assert.Equal(Now, File.ReadAllText(Live("presets/zz-r-a.json")));
            Assert.Equal(Now, File.ReadAllText(Live("presets/zz-r-b.json")));
        }
        finally { CleanRestore(); }
    }

    [Fact]
    public void Undo_puts_back_the_state_from_before_the_restore()
    {
        CleanRestore();
        try
        {
            Put(Copy(Day1, "presets/zz-r-a.json"), Good);
            Put(Live("presets/zz-r-a.json"), Now);
            Assert.True(SafeFile.Restore(Day1));
            Assert.True(SafeFile.CanUndo);
            Assert.True(SafeFile.UndoRestore());
            Assert.Equal(Now, File.ReadAllText(Live("presets/zz-r-a.json")));
            Assert.False(SafeFile.CanUndo);
        }
        finally { CleanRestore(); }
    }

    [Fact]
    public void Day_that_is_not_a_date_is_refused()
    {
        CleanRestore();
        try
        {
            Put(Copy(Day1, "presets/zz-r-a.json"), Good);
            Put(Live("presets/zz-r-a.json"), Now);
            Assert.False(SafeFile.Restore("..\\..\\presets"));
            Assert.False(SafeFile.Restore("2001-13-40"));
            Assert.False(SafeFile.Restore("before-restore"));
            Assert.Equal(Now, File.ReadAllText(Live("presets/zz-r-a.json")));
            Assert.False(SafeFile.UndoRestore());
        }
        finally { CleanRestore(); }
    }
}
