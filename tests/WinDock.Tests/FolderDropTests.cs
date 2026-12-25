using WinDock.Services;

namespace WinDock.Tests;

public class FolderDropTests
{
    [Theory]
    [InlineData(@"C:\a\x.txt", @"C:\b", false, false, false)]
    [InlineData(@"D:\x.txt", @"C:\b", false, false, true)]
    [InlineData(@"C:\a\x.txt", @"C:\b", true, false, true)]
    [InlineData(@"D:\x.txt", @"C:\b", false, true, false)]
    public void Ctrl_copies_shift_moves_and_no_key_copies_only_across_drives(string source, string folder, bool ctrl, bool shift, bool expected)
    {
        Assert.Equal(expected, FolderDrop.Copies(source, folder, ctrl, shift));
    }

    [Theory]
    [InlineData(@"C:\a\x.txt", @"C:\b", true)]
    [InlineData(@"C:\b", @"C:\b", false)]
    [InlineData(@"C:\b\", @"C:\b", false)]
    [InlineData(@"c:\B", @"C:\b", false)]
    [InlineData(@"C:\b\x.txt", @"C:\b", false)]
    [InlineData(@"C:\a", @"C:\a\b", false)]
    [InlineData(@"C:\ab", @"C:\a", true)]
    [InlineData(@"C:\a", @"C:\ab", true)]
    public void Refuses_the_folder_itself_its_parent_and_its_ancestors(string source, string folder, bool expected)
    {
        Assert.Equal(expected, FolderDrop.Accepts([source], folder));
    }

    [Fact]
    public void One_refused_item_refuses_the_whole_drop()
    {
        Assert.False(FolderDrop.Accepts([@"C:\a\x.txt", @"C:\b"], @"C:\b"));
    }
}
