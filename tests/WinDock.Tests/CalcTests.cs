using System.Globalization;
using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

public class CalcTests
{
    static readonly CultureInfo En = CultureInfo.InvariantCulture;
    static readonly CultureInfo Pt = new("pt-BR");

    static string Show(string text) => Calc.Evaluate(text).Value is { } value ? Calc.Format(value, En) : Calc.Empty;

    [Theory]
    [InlineData("2 + 3 * 4", "14")]
    [InlineData("(2 + 3) * 4", "20")]
    [InlineData("10 - 4 - 3", "3")]
    [InlineData("8 / 2 / 2", "2")]
    [InlineData("2 ^ 3 ^ 2", "512")]
    [InlineData("-2 ^ 2", "-4")]
    [InlineData("2 ^ -1", "0.5")]
    [InlineData("0.1 + 0.2", "0.3")]
    [InlineData("7 × 6", "42")]
    [InlineData("9 ÷ 4", "2.25")]
    [InlineData("7 x 6", "42")]
    public void Operators_follow_the_usual_precedence(string text, string expected) =>
        Assert.Equal(expected, Show(text));

    [Theory]
    [InlineData("200 + 10%", "220")]
    [InlineData("200 - 10%", "180")]
    [InlineData("200 * 10%", "20")]
    [InlineData("200 + -10%", "180")]
    [InlineData("50%", "0.5")]
    [InlineData("(2 + 3)%", "0.05")]
    public void Percent_is_relative_to_the_left_side_of_plus_and_minus(string text, string expected) =>
        Assert.Equal(expected, Show(text));

    [Theory]
    [InlineData("+5", "5")]
    [InlineData("--5", "5")]
    [InlineData("3 - -2", "5")]
    [InlineData("2 * -3", "-6")]
    public void Signs_in_front_of_numbers(string text, string expected) =>
        Assert.Equal(expected, Show(text));

    [Theory]
    [InlineData("1,5 + 1,5", "3")]
    [InlineData("1.5 + 1.5", "3")]
    [InlineData("1.000,5 + 1", "1,001.5")]
    [InlineData("1,000.5 + 1", "1,001.5")]
    [InlineData("1.234.567", "1,234,567")]
    [InlineData("1,234,567.891", "1,234,567.891")]
    [InlineData("1.000", "1")]
    [InlineData(".5", "0.5")]
    public void Comma_and_dot_are_decimal_or_thousands_separators(string text, string expected) =>
        Assert.Equal(expected, Show(text));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("2 +")]
    [InlineData("(2 + 3")]
    [InlineData("2 3")]
    [InlineData("abc")]
    [InlineData("1e5")]
    [InlineData("1,5,3")]
    [InlineData("1.5.3")]
    [InlineData("5.")]
    [InlineData("*2")]
    [InlineData("%")]
    public void Incomplete_or_invalid_gives_no_result_and_no_error(string text)
    {
        var (value, undefined) = Calc.Evaluate(text);
        Assert.Null(value);
        Assert.False(undefined);
    }

    [Theory]
    [InlineData("1 / 0")]
    [InlineData("10 / (5 - 5)")]
    [InlineData("0 ^ -1")]
    [InlineData("10 ^ 30")]
    [InlineData("79228162514264337593543950335 + 1")]
    [InlineData("(-8) ^ 0.5")]
    public void Division_by_zero_and_huge_numbers_are_undefined(string text)
    {
        var (value, undefined) = Calc.Evaluate(text);
        Assert.Null(value);
        Assert.True(undefined);
    }

    [Fact]
    public void Input_is_limited_to_200_characters()
    {
        Assert.Equal("0", Show("0+" + new string('0', 198)));
        var (value, undefined) = Calc.Evaluate("0+" + new string('0', 199));
        Assert.Null(value);
        Assert.False(undefined);
    }

    [Fact]
    public void Parentheses_are_limited_to_50_levels()
    {
        Assert.Equal("1", Show(new string('(', 50) + "1" + new string(')', 50)));
        var (value, undefined) = Calc.Evaluate(new string('(', 51) + "1" + new string(')', 51));
        Assert.Null(value);
        Assert.False(undefined);
    }

    [Fact]
    public void A_long_run_of_signs_does_not_break_the_parser()
    {
        Assert.Equal("1", Show(new string('-', 198) + "1"));
    }

    [Theory]
    [InlineData(1234567.5, "1,234,567.5", "1.234.567,5")]
    [InlineData(0.1 + 0.2, "0.3", "0,3")]
    [InlineData(1.23456789012, "1.2345678901", "1,2345678901")]
    [InlineData(-0.00000000001, "0", "0")]
    public void Results_show_up_to_10_decimals_in_the_language_format(double value, string en, string pt)
    {
        var number = (decimal)value;
        Assert.Equal(en, Calc.Format(number, En));
        Assert.Equal(pt, Calc.Format(number, Pt));
    }

    [Fact]
    public void Copied_result_has_no_thousands_separator_and_reads_back_the_same()
    {
        Assert.Equal("1234", Calc.Plain(1234, Pt));
        Assert.Equal("1234567,5", Calc.Plain(1234567.5m, Pt));
        Assert.Equal("1234567.5", Calc.Plain(1234567.5m, En));
        Assert.Equal(1234m, Calc.Evaluate(Calc.Plain(1234, Pt)).Value);
    }

    [Fact]
    public void Recent_keeps_the_last_five_without_repeats()
    {
        var calc = new CalcWidget("calc", new WidgetSpec { Kind = WidgetSpec.Calc });
        foreach (var n in Enumerable.Range(1, 6)) calc.Remember($"{n}+1");
        calc.Remember("3+1");
        Assert.Equal(new[] { "3+1", "6+1", "5+1", "4+1", "2+1" }, calc.Recent);
    }
}
