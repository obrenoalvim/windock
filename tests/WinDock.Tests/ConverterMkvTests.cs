using System.Diagnostics;
using WinDock.Services;

namespace WinDock.Tests;

public class ConverterMkvTests
{
    [Fact]
    public async Task Mkv_keeps_the_subtitles_of_a_phone_video_that_also_carries_data()
    {
        if (Converter.Ffmpeg() is null) return;
        var folder = Directory.CreateTempSubdirectory("windock-mkv").FullName;
        try
        {
            var subtitles = Path.Combine(folder, "a.srt");
            var source = Path.Combine(folder, "a.mov");
            File.WriteAllText(subtitles, "1\n00:00:00,000 --> 00:00:01,000\nHello subtitle\n");
            using (var make = Process.Start(new ProcessStartInfo(Converter.Ffmpeg()!,
                $"-v error -nostdin -f lavfi -i testsrc=d=1:s=64x64 -i \"{subtitles}\" -timecode 01:00:00:00 -pix_fmt yuv420p -c:s mov_text \"{source}\"") { CreateNoWindow = true })!)
                await make.WaitForExitAsync();
            var mkv = Converter.Targets.Single(t => t.Id == "mkv");
            var output = Converter.OutputFor(source, mkv);

            Assert.Null(await Converter.Run(source, output, mkv, 1, new Progress<double>(), CancellationToken.None));

            Assert.Contains("Hello subtitle", File.ReadAllText(output, System.Text.Encoding.Latin1));
        }
        finally { Directory.Delete(folder, true); }
    }

    [Theory]
    [InlineData(@"C:\a\clip.MOV", true)]
    [InlineData(@"C:\a\clip.mp4", true)]
    [InlineData(@"C:\a\tv.ts", false)]
    public void Only_text_subtitles_of_mp4_like_files_are_rewritten(string source, bool rewritten) =>
        Assert.Equal(rewritten, Converter.ArgsFor(Converter.Targets.Single(t => t.Id == "mkv"), source).Contains("srt"));
}
