using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

public class NoticeSoundTests
{
    static readonly DateTime Now = new(2026, 5, 1, 10, 0, 0);

    sealed class Probe(string key, WidgetSpec spec) : WidgetTile(key, spec)
    {
        protected override CompactFace Compact() => new("");
        public override void Tick(DateTime now) { }
        public void Say(string text) => Confirm(text);
    }

    [Fact]
    public void A_notice_rings_when_sound_is_on_and_nothing_rang_recently()
    {
        Assert.True(NoticeSound.ShouldPlay(true, false, null, Now));
    }

    [Fact]
    public void A_clock_set_back_does_not_silence_the_next_notice()
    {
        Assert.True(NoticeSound.ShouldPlay(true, false, Now.AddHours(1), Now));
    }

    [Fact]
    public void A_confirmation_does_not_ring()
    {
        Assert.False(NoticeSound.ShouldPlay(true, true, null, Now));
        var rings = 0;
        var sound = new NoticeSound(() => rings++);
        sound.Ring(true, true, Now);
        Assert.Equal(0, rings);
        sound.Ring(true, false, Now);
        Assert.Equal(1, rings);
    }

    [Fact]
    public void Nothing_rings_when_sound_is_off()
    {
        var rings = 0;
        new NoticeSound(() => rings++).Ring(false, false, Now);
        Assert.Equal(0, rings);
    }

    [Fact]
    public void Notices_within_two_seconds_ring_once()
    {
        var rings = 0;
        var sound = new NoticeSound(() => rings++);
        sound.Ring(true, false, Now);
        sound.Ring(true, false, Now.AddMilliseconds(500));
        sound.Ring(true, false, Now.AddMilliseconds(1999));
        Assert.Equal(1, rings);
        sound.Ring(true, false, Now.AddSeconds(2));
        Assert.Equal(2, rings);
    }

    [Fact]
    public void A_confirmation_is_raised_apart_from_the_alerts()
    {
        var alerts = new List<string>();
        var confirmed = new List<string>();
        var probe = new Probe("probe", new WidgetSpec { Kind = WidgetSpec.Clock });
        probe.Alert += alerts.Add;
        probe.Confirmed += confirmed.Add;
        probe.Say("cor copiada");
        Assert.Empty(alerts);
        Assert.Equal(["cor copiada"], confirmed);
    }

    [Fact]
    public void Settings_from_an_older_version_have_sound_on_and_it_round_trips_off()
    {
        Assert.True(Settings.Parse("""{ "autoSwitch": true }""").Dock.Sound);
        Assert.False(Settings.Parse("""{ "dock": { "sound": false } }""").Dock.Sound);
    }
}
