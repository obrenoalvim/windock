using System.IO;
using System.Windows;
using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

public class PasswordTests
{
    const string Ambiguous = "0O1lI";

    static PasswordOptions Everything(int length) => new(length, true, true, true, false);

    [Theory]
    [InlineData(8)]
    [InlineData(20)]
    [InlineData(64)]
    public void Length_matches_the_requested_size(int length)
    {
        Assert.Equal(length, Passwords.Generate(Everything(length)).Length);
    }

    [Fact]
    public void Every_enabled_group_appears_in_each_password()
    {
        for (var i = 0; i < 200; i++)
        {
            var password = Passwords.Generate(Everything(Passwords.MinLength));
            Assert.Contains(password, char.IsAsciiLetterLower);
            Assert.Contains(password, char.IsAsciiLetterUpper);
            Assert.Contains(password, char.IsAsciiDigit);
            Assert.Contains(password, c => "!@#$%&*-_=+?".Contains(c));
        }
    }

    [Fact]
    public void Ambiguous_characters_stay_out_when_avoided()
    {
        for (var i = 0; i < 200; i++)
        {
            var password = Passwords.Generate(new PasswordOptions(Passwords.MaxLength, true, true, true, true));
            Assert.DoesNotContain(password, c => Ambiguous.Contains(c));
        }
    }

    [Fact]
    public void Only_lowercase_letters_when_the_other_groups_are_off()
    {
        var password = Passwords.Generate(new PasswordOptions(40, false, false, false, false));
        Assert.All(password, c => Assert.True(char.IsAsciiLetterLower(c)));
    }

    [Fact]
    public void Read_falls_back_to_defaults_for_missing_or_invalid_text()
    {
        var defaults = new PasswordOptions(Passwords.DefaultLength, true, true, true, false);
        Assert.Equal(defaults, Passwords.Read(null));
        Assert.Equal(defaults, Passwords.Read(""));
        Assert.Equal(defaults, Passwords.Read("abc def ghi jkl mno"));
    }

    [Theory]
    [InlineData("3 1 1 1 1", 8)]
    [InlineData("500 1 1 1 1", 64)]
    public void Length_is_clamped_to_the_allowed_range(string text, int expected)
    {
        Assert.Equal(expected, Passwords.Read(text).Length);
    }

    [Fact]
    public void Flags_accept_only_zero_or_one_and_keep_the_default_otherwise()
    {
        Assert.Equal(new PasswordOptions(12, false, true, false, true), Passwords.Read("12 0 x 0 1"));
    }

    [Fact]
    public void Options_survive_the_widget_text()
    {
        var options = new PasswordOptions(33, false, true, false, true);
        Assert.Equal(options, Passwords.Read(Passwords.Format(options)));
        var widget = new PasswordWidget("pw", new WidgetSpec { Kind = WidgetSpec.Password });
        widget.Set(options);
        Assert.Equal(options, widget.Options);
    }

    [Fact]
    public void Copied_password_carries_the_formats_that_keep_it_out_of_histories()
    {
        var data = Passwords.Package("s3cret-Pass");
        Assert.Equal("s3cret-Pass", data.GetData(System.Windows.DataFormats.UnicodeText));
        Assert.Contains("ExcludeClipboardContentFromMonitorProcessing", data.GetFormats());
        Assert.Contains("CanIncludeInClipboardHistory", data.GetFormats());
        Assert.Contains("CanUploadToCloudClipboard", data.GetFormats());
        Assert.Equal(new byte[4], Flag(data, "ExcludeClipboardContentFromMonitorProcessing"));
        Assert.Equal(new byte[4], Flag(data, "CanIncludeInClipboardHistory"));
        Assert.Equal(new byte[4], Flag(data, "CanUploadToCloudClipboard"));
        Assert.True(ClipHistory.IsPrivate(data.GetFormats(), null));
    }

    static byte[] Flag(DataObject data, string format) => ((MemoryStream)data.GetData(format)!).ToArray();
}
