using WinDock.Services;

namespace WinDock.Tests;

public class ErrorLogTests
{
    static void InScratch(Action<string> test)
    {
        var dir = Path.Combine(Path.GetTempPath(), "windock-errorlog-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try { test(dir); }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Write_appends_to_the_same_file()
    {
        InScratch(dir =>
        {
            var path = Path.Combine(dir, "error.log");
            ErrorLog.Write(new Exception("primeiro"), path, 1024 * 1024);
            ErrorLog.Write(new Exception("segundo"), path, 1024 * 1024);
            var text = File.ReadAllText(path);
            Assert.Contains("primeiro", text);
            Assert.Contains("segundo", text);
            Assert.False(File.Exists(Path.Combine(dir, "error.old.log")));
        });
    }

    [Fact]
    public void Past_the_limit_the_old_part_moves_to_error_old_log()
    {
        InScratch(dir =>
        {
            var path = Path.Combine(dir, "error.log");
            ErrorLog.Write(new Exception("antigo"), path, 1);
            ErrorLog.Write(new Exception("novo"), path, 1);
            Assert.Contains("antigo", File.ReadAllText(Path.Combine(dir, "error.old.log")));
            var current = File.ReadAllText(path);
            Assert.Contains("novo", current);
            Assert.DoesNotContain("antigo", current);
        });
    }

    [Fact]
    public void Rolling_over_twice_keeps_only_two_files()
    {
        InScratch(dir =>
        {
            var path = Path.Combine(dir, "error.log");
            ErrorLog.Write(new Exception("registro-a"), path, 1);
            ErrorLog.Write(new Exception("registro-b"), path, 1);
            ErrorLog.Write(new Exception("registro-c"), path, 1);
            Assert.Equal(2, Directory.GetFiles(dir).Length);
            var old = File.ReadAllText(Path.Combine(dir, "error.old.log"));
            Assert.Contains("registro-b", old);
            Assert.DoesNotContain("registro-a", old);
            var current = File.ReadAllText(path);
            Assert.Contains("registro-c", current);
            Assert.DoesNotContain("registro-b", current);
        });
    }

    [Fact]
    public void Fifty_parallel_writes_leave_fifty_records()
    {
        InScratch(dir =>
        {
            var path = Path.Combine(dir, "error.log");
            Parallel.For(0, 50, i => ErrorLog.Write(new Exception("registro-" + i), path, 1024 * 1024));
            var text = File.ReadAllText(path);
            Assert.Equal(50, text.Split("System.Exception: registro-").Length - 1);
        });
    }

    [Fact]
    public void A_file_locked_by_another_process_does_not_throw()
    {
        InScratch(dir =>
        {
            var path = Path.Combine(dir, "error.log");
            using var locked = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
            var error = Record.Exception(() => ErrorLog.Write(new Exception("preso"), path, 1024 * 1024));
            Assert.Null(error);
        });
    }
}
