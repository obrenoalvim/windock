using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Views;

public sealed class MusicPanel : Flyout
{
    readonly MusicWidget music;
    readonly MediaSessions media = MediaSessions.Shared;
    readonly Lyrics lyrics = Lyrics.Shared;
    const double CardWidth = 280;
    readonly StackPanel body = new();
    readonly StackPanel lines = new();
    readonly ScrollViewer scroll;
    readonly DispatcherTimer clock = new() { Interval = TimeSpan.FromMilliseconds(250) };
    readonly List<TextBlock> rows = [];
    string? shownKey;
    LyricsResult? result;
    double askedLength;
    bool lengthFixed;
    DateTime retryAt;
    DateTime pauseUntil;
    int current = -1;
    bool asking;

    public MusicPanel(MusicWidget music, bool dark) : base(dark)
    {
        this.music = music;
        scroll = new ScrollViewer
        {
            Content = lines,
            Width = CardWidth,
            Height = 150,
            Margin = new Thickness(0, 8, 0, 0),
            Focusable = false,
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden
        };
        scroll.PreviewMouseWheel += (_, _) => pauseUntil = DateTime.Now.AddSeconds(5);
        clock.Tick += (_, _) => Beat();
        SetBody(body);
        Render();
        media.Changed += Render;
        Closed += (_, _) =>
        {
            media.Changed -= Render;
            clock.Stop();
        };
    }

    void Render()
    {
        body.Children.Clear();
        var all = media.All;
        if (all.Count == 0)
        {
            body.Width = 300;
            body.Children.Add(Text(Loc.T("musicTitle"), 13, font: Display));
            var idle = Text(Loc.T("musicIdleLong"), 11, muted: true);
            idle.TextWrapping = TextWrapping.Wrap;
            idle.Margin = new Thickness(0, 10, 0, 2);
            body.Children.Add(idle);
            return;
        }

        body.Width = double.NaN;
        if (all.Count == 1)
        {
            body.Children.Add(all[0].Cover is null ? Card(all[0]) : Framed(all[0], new Thickness(-16, -14, -16, -14), new Thickness(16, 14, 16, 14), 17));
        }
        else
        {
            var row = new WrapPanel { MaxWidth = 3 * (CardWidth + 24 + 10), Margin = new Thickness(-5) };
            foreach (var now in all) row.Children.Add(Framed(now, new Thickness(5), new Thickness(12), 14));
            body.Children.Add(row);
        }
        Sync(media.Current);
        if (result is null) PaintLines();
        body.Children.Add(LyricsBlock());
    }

    void Sync(MediaInfo? now)
    {
        if (!music.LyricsOn || now is null)
        {
            shownKey = null;
            clock.Stop();
            return;
        }
        if (!clock.IsEnabled) clock.Start();
        var key = TrackKey(now);
        if (key == shownKey) return;
        shownKey = key;
        lengthFixed = false;
        result = null;
        scroll.ScrollToTop();
        Load(now, key);
    }

    async void Load(MediaInfo now, string key)
    {
        var length = askedLength = MediaSessions.Length(now);
        var found = await lyrics.Get(now.Title, now.Artist, length);
        if (key != shownKey || length != askedLength) return;
        result = found;
        if (found.State == LyricsState.Offline) retryAt = DateTime.Now + Lyrics.Retry;
        PaintLines();
    }

    void Beat()
    {
        if (media.Current is not { } now) return;
        if (result?.State == LyricsState.Offline && DateTime.Now >= retryAt)
        {
            shownKey = null;
            Sync(now);
            PaintLines();
        }
        else if (!lengthFixed && result is not null && Lyrics.LengthArrived(askedLength, MediaSessions.Length(now)))
        {
            lengthFixed = true;
            Load(now, TrackKey(now));
        }
        if (result is not { Synced: true, State: LyricsState.Ok } || rows.Count != result.Lines.Count) return;
        if (MediaSessions.Position(now) is not { } at) return;
        var index = Lyrics.LineAt(result.Lines, at.TotalSeconds);
        if (index == current) return;
        Highlight(index);
        if (index >= 0 && DateTime.Now >= pauseUntil) Center(index);
    }

    void Highlight(int index)
    {
        current = index;
        for (var i = 0; i < rows.Count; i++)
        {
            rows[i].Foreground = i == index ? Ink : Muted;
            rows[i].FontWeight = i == index ? FontWeights.Bold : FontWeights.Normal;
        }
    }

    void Center(int index)
    {
        scroll.UpdateLayout();
        var row = rows[index];
        var top = row.TranslatePoint(new Point(0, 0), lines).Y;
        scroll.ScrollToVerticalOffset(Math.Max(0, top + row.ActualHeight / 2 - scroll.ViewportHeight / 2));
    }

    void PaintLines()
    {
        lines.Children.Clear();
        rows.Clear();
        current = -1;
        if (result is null)
        {
            lines.Children.Add(Note(Loc.T("lyricsLoading")));
            return;
        }
        if (result.State != LyricsState.Ok)
        {
            lines.Children.Add(Note(Loc.T(result.State == LyricsState.Offline ? "lyricsOffline" : "lyricsNone")));
            return;
        }
        foreach (var line in result.Lines)
        {
            var row = Text(line.Text, 13, muted: result.Synced);
            row.TextWrapping = TextWrapping.Wrap;
            row.TextTrimming = TextTrimming.None;
            row.Margin = new Thickness(0, 3, 0, 3);
            rows.Add(row);
            if (line.Seconds is { } at)
            {
                void Seek() => _ = media.Seek(null, TimeSpan.FromSeconds(at));
                var jump = Bare(row, Loc.F("lyricsSeek", line.Text), Seek);
                jump.GotKeyboardFocus += (_, _) => row.Background = Hover;
                jump.LostKeyboardFocus += (_, _) => row.Background = Brushes.Transparent;
                lines.Children.Add(jump);
            }
            else lines.Children.Add(row);
        }
    }

    UIElement LyricsBlock()
    {
        var box = new StackPanel { Width = CardWidth, Margin = new Thickness(0, 12, 0, 0) };
        if (media.Current is null) return box;
        if (music.LyricsOn)
        {
            box.Children.Add(Choice(Loc.T("lyricsHide"), () =>
            {
                music.SetLyrics(false);
                Render();
            }));
            if (scroll.Parent is Panel old) old.Children.Remove(scroll);
            box.Children.Add(scroll);
        }
        else if (asking)
        {
            box.Children.Add(Consent());
        }
        else
        {
            box.Children.Add(Choice(Loc.T("lyricsButton"), () =>
            {
                if (music.LyricsAllowed) music.SetLyrics(true);
                else asking = true;
                Render();
            }));
        }
        return box;
    }

    UIElement Consent()
    {
        var panel = new StackPanel();
        panel.Children.Add(Note(Loc.T("lyricsConsent")));
        var choices = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
        var show = Choice(Loc.T("lyricsShow"), () =>
        {
            music.AllowLyrics();
            music.SetLyrics(true);
            asking = false;
            Render();
        });
        show.Margin = new Thickness(0, 0, 6, 0);
        choices.Children.Add(show);
        choices.Children.Add(Choice(Loc.T("lyricsCancel"), () =>
        {
            asking = false;
            Render();
        }));
        panel.Children.Add(choices);
        return panel;
    }

    Button Choice(string label, Action click)
    {
        var face = Action(label, click);
        var button = Bare(face, label, click);
        button.GotKeyboardFocus += (_, _) => face.BorderBrush = Ink;
        button.LostKeyboardFocus += (_, _) => face.BorderBrush = Track;
        return button;
    }

    TextBlock Note(string text)
    {
        var note = Text(text, 11, muted: true);
        note.TextWrapping = TextWrapping.Wrap;
        note.TextTrimming = TextTrimming.None;
        note.Margin = new Thickness(0, 4, 0, 4);
        AutomationProperties.SetLiveSetting(note, AutomationLiveSetting.Polite);
        Dispatcher.BeginInvoke(() =>
        {
            if (note.Parent is null || (note.Parent == lines && !music.LyricsOn)) return;
            UIElementAutomationPeer.CreatePeerForElement(note)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        });
        return note;
    }

    static string TrackKey(MediaInfo now) => $"{now.Title}|{now.Artist}";

    Grid Framed(MediaInfo now, Thickness margin, Thickness padding, double radius)
    {
        var corner = new CornerRadius(radius);
        var frame = new Grid { Margin = margin };
        if (MusicWidget.Smear(now.Cover) is { } smear)
        {
            frame.Children.Add(new Border { CornerRadius = corner, Background = new ImageBrush(smear) { Stretch = Stretch.Fill } });
            frame.Children.Add(new Border { CornerRadius = corner, Background = Shade });
        }
        else frame.Children.Add(new Border { CornerRadius = corner, Background = Hover });
        frame.Children.Add(new Border { Padding = padding, Child = Card(now) });
        return frame;
    }

    static readonly Brush Shade = Paint("#66000000");
    static readonly Brush CoverInk = Paint("#F4EFE7");
    static readonly Brush CoverMuted = Paint("#CCF4EFE7");
    static readonly Brush CoverHover = Paint("#2EFFFFFF");
    static readonly Brush CoverTrack = Paint("#4DFFFFFF");

    StackPanel Card(MediaInfo now)
    {
        var lit = now.Cover is not null;
        TextBlock Lit(TextBlock text, bool muted = false)
        {
            if (lit) text.Foreground = muted ? CoverMuted : CoverInk;
            return text;
        }

        var card = new StackPanel { Width = CardWidth };
        var art = new Border
        {
            Width = 76,
            Height = 76,
            CornerRadius = new CornerRadius(12),
            Background = Track,
            Child = now.Cover is null ? Centered(Glyph("\uE8D6", 26)) : null
        };
        if (now.Cover is { } cover) art.Background = new ImageBrush(cover) { Stretch = Stretch.UniformToFill };

        var title = Lit(Text(now.Title, 13));
        title.FontWeight = FontWeights.Bold;
        title.TextWrapping = TextWrapping.Wrap;
        title.MaxHeight = 36;
        var info = new StackPanel { Margin = new Thickness(14, 2, 0, 0), VerticalAlignment = VerticalAlignment.Center, Children = { title } };
        if (now.Artist.Length > 0) info.Children.Add(Spaced(Lit(Text(now.Artist, 11, muted: true), true), 3));
        if (Source(now.AppId) is { } app) info.Children.Add(Spaced(Lit(Text(app, 10, muted: true), true), 6));

        var top = new DockPanel();
        DockPanel.SetDock(art, Dock.Left);
        top.Children.Add(art);
        top.Children.Add(info);
        card.Children.Add(top);

        var controls = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 16, 0, 2) };
        controls.Children.Add(Round("\uE892", () => _ = media.Previous(now), now.CanPrevious, 38, lit, Loc.F("musicPreviousOf", now.Title)));
        controls.Children.Add(Round(now.Playing ? "\uE769" : "\uE768", () => _ = media.Toggle(now), true, 48, lit, Loc.F(now.Playing ? "musicPauseOf" : "musicPlayOf", now.Title)));
        controls.Children.Add(Round("\uE893", () => _ = media.Next(now), now.CanNext, 38, lit, Loc.F("musicNextOf", now.Title)));
        card.Children.Add(controls);
        return card;
    }

    static UIElement Centered(TextBlock glyph)
    {
        glyph.HorizontalAlignment = HorizontalAlignment.Center;
        return glyph;
    }

    static TextBlock Spaced(TextBlock text, double top)
    {
        text.Margin = new Thickness(0, top, 0, 0);
        return text;
    }

    Button Round(string glyph, Action click, bool enabled, double size, bool lit, string name)
    {
        var icon = Glyph(glyph, size * 0.36);
        icon.HorizontalAlignment = HorizontalAlignment.Center;
        var (rest, hover) = lit ? (CoverHover, CoverTrack) : (Hover, Track);
        if (lit) icon.Foreground = CoverInk;
        var face = new Border
        {
            Width = size,
            Height = size,
            CornerRadius = new CornerRadius(size / 2),
            Margin = new Thickness(8, 0, 8, 0),
            Background = rest,
            Opacity = enabled ? 1 : 0.35,
            VerticalAlignment = VerticalAlignment.Center,
            Child = icon
        };
        var button = Bare(face, name, click);
        button.IsEnabled = enabled;
        button.Cursor = enabled ? Cursors.Hand : Cursors.Arrow;
        button.VerticalAlignment = VerticalAlignment.Center;
        button.MouseEnter += (_, _) =>
        {
            if (enabled) face.Background = hover;
        };
        button.MouseLeave += (_, _) => face.Background = rest;
        button.GotKeyboardFocus += (_, _) => face.Background = hover;
        button.LostKeyboardFocus += (_, _) => face.Background = rest;
        return button;
    }

    static string? Source(string? appId)
    {
        if (string.IsNullOrWhiteSpace(appId)) return null;
        if (appId.Contains('!')) return ShellIcons.NameForAppId(appId);
        var name = appId.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? appId[..^4] : appId;
        return name.Length > 0 ? char.ToUpperInvariant(name[0]) + name[1..] : null;
    }
}
