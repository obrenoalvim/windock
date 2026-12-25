using WinDock.Services;

namespace WinDock.Tests;

public class RecentFilesTests
{
    const string Editor = @"C:\Apps\Editor\editor.exe";
    const string Other = @"C:\Apps\Other\other.exe";

    [Fact]
    public void Keeps_the_newest_eight_in_order()
    {
        var links = Enumerable.Range(0, 10).Select(i => $"link{i}").ToList();
        var picked = RecentFiles.Pick(Editor, links, l => $@"C:\docs\{l}.txt", _ => Editor, _ => true);
        Assert.Equal(Enumerable.Range(0, 8).Select(i => $@"C:\docs\link{i}.txt"), picked);
    }

    [Fact]
    public void Looks_only_at_the_sixty_newest_links()
    {
        var links = Enumerable.Range(0, 61).Select(i => $"link{i}").ToList();
        var picked = RecentFiles.Pick(Editor, links, l => l == "link60" ? @"C:\docs\old.md" : $@"C:\docs\{l}.pdf", ext => ext == ".md" ? Editor : Other, _ => true);
        Assert.Empty(picked);
    }

    [Fact]
    public void Discards_folders_network_paths_missing_files_duplicates_and_other_programs()
    {
        var targets = new Dictionary<string, string>
        {
            ["a"] = @"C:\docs\a.txt",
            ["b"] = @"C:\docs",
            ["c"] = @"\\server\share\c.txt",
            ["d"] = @"C:\docs\gone.txt",
            ["e"] = @"C:\docs\e.pdf",
            ["f"] = @"C:\docs\a.txt",
            ["g"] = @"C:\docs\g.txt"
        };
        var existing = new HashSet<string> { @"C:\docs\a.txt", @"\\server\share\c.txt", @"C:\docs\e.pdf", @"C:\docs\g.txt" };
        var picked = RecentFiles.Pick(Editor, targets.Keys, l => targets[l], ext => ext == ".txt" ? Editor.ToUpperInvariant() : Other, existing.Contains);
        Assert.Equal([@"C:\docs\a.txt", @"C:\docs\g.txt"], picked);
    }
}
