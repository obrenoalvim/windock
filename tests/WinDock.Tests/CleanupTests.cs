using WinDock.Services;

namespace WinDock.Tests;

public class CleanupTests
{
    [Fact]
    public async Task Cleaning_a_folder_link_leaves_the_link_and_its_target_alone()
    {
        var root = Path.Combine(Path.GetTempPath(), "windock-link-" + Guid.NewGuid().ToString("N"));
        var target = Path.Combine(root, "target");
        var link = Path.Combine(root, "link");
        var kept = Path.Combine(target, "keep.txt");
        Directory.CreateDirectory(target);
        File.WriteAllText(kept, "keep");
        try
        {
            Directory.CreateSymbolicLink(link, target);
            var size = Cleanup.SizeOf(link);

            var result = await Cleanup.Clean(new CleanupCategory("temp", CleanupMethod.Delete, true, [link], 0, 1, []));

            Assert.True(File.Exists(kept));
            Assert.Equal(0, size);
            Assert.True(Directory.Exists(link));
            Assert.Equal(new CleanupResult(0, 0, 0), result);
        }
        finally
        {
            if (Directory.Exists(link)) Directory.Delete(link);
            Directory.Delete(root, true);
        }
    }
}
