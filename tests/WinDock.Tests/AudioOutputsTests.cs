using WinDock.Services;

namespace WinDock.Tests;

public class AudioOutputsTests
{
    static readonly AudioDevice Speakers = new("a", "Speakers", true);
    static readonly AudioDevice Headset = new("b", "Headset", false);

    [Fact]
    public void Same_devices_keep_the_list() =>
        Assert.False(Audio.OutputsChanged([Speakers, Headset], [Speakers with { }, Headset with { }]));

    [Fact]
    public void Removed_added_or_new_default_redraws_the_list()
    {
        Assert.True(Audio.OutputsChanged([Speakers, Headset], [Speakers]));
        Assert.True(Audio.OutputsChanged([Speakers], [Speakers, Headset]));
        Assert.True(Audio.OutputsChanged([Speakers, Headset], [Speakers with { IsDefault = false }, Headset with { IsDefault = true }]));
    }
}
