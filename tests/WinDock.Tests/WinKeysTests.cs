using WinDock.Services;

namespace WinDock.Tests;

public class WinKeysTests
{
    [Theory]
    [InlineData(0x31, true, false, false, 1)]
    [InlineData(0x39, true, false, false, 9)]
    [InlineData(0x30, true, false, false, 0)]
    [InlineData(0x3A, true, false, false, 0)]
    [InlineData(0x31, false, false, false, 0)]
    [InlineData(0x31, true, true, false, 0)]
    [InlineData(0x31, true, false, true, 0)]
    public void Only_win_with_a_digit_from_one_to_nine_and_no_ctrl_or_alt_is_a_slot(int key, bool win, bool ctrl, bool alt, int expected)
    {
        Assert.Equal(expected, WinKeys.Slot(key, win, ctrl, alt));
    }
}
