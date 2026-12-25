using WinDock.Services;

namespace WinDock.Tests;

public class ConverterNameTests
{
    static string Image2(string path) => path.Replace("%d", "1");

    [Fact]
    public async Task Image_names_that_look_like_a_sequence_are_taken_literally()
    {
        var folder = Directory.CreateTempSubdirectory("windock-names").FullName;
        try
        {
            var source = Path.Combine(folder, "foto%d.png");
            var output = Path.Combine(folder, "foto%d.jpg");
            File.WriteAllText(source, "chosen");
            File.WriteAllText(Path.Combine(folder, "foto1.png"), "other");
            File.WriteAllText(Path.Combine(folder, "foto1.jpg"), "keep");

            var error = await Converter.WithLiteralNames(source, output, (from, to) =>
            {
                File.Copy(Image2(from), Image2(to), true);
                return Task.FromResult<string?>(null);
            });

            Assert.Null(error);
            Assert.Equal("chosen", File.ReadAllText(output));
            Assert.Equal("keep", File.ReadAllText(Path.Combine(folder, "foto1.jpg")));
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public async Task Failed_conversion_of_a_sequence_like_name_leaves_no_output()
    {
        var folder = Directory.CreateTempSubdirectory("windock-names").FullName;
        try
        {
            var source = Path.Combine(folder, "foto%d.png");
            File.WriteAllText(source, "chosen");

            var error = await Converter.WithLiteralNames(source, Path.Combine(folder, "foto%d.jpg"), (_, to) =>
            {
                File.WriteAllText(to, "half");
                return Task.FromResult<string?>("broken");
            });

            Assert.Equal("broken", error);
            Assert.Equal([source], Directory.GetFiles(folder));
        }
        finally { Directory.Delete(folder, true); }
    }
}
