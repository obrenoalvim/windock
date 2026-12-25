using System.Globalization;
using WinDock.Services;

namespace WinDock.Tests;

public class UnitsTests
{
    static readonly CultureInfo En = CultureInfo.InvariantCulture;
    static readonly CultureInfo Pt = new("pt-BR");

    [Theory]
    [InlineData("length", "mi", "km", 1, "1.60934")]
    [InlineData("mass", "lb", "g", 1, "453.592")]
    [InlineData("temperature", "F", "C", 212, "100")]
    [InlineData("volume", "cup", "ml", 1, "240")]
    [InlineData("area", "acre", "m2", 1, "4046.86")]
    [InlineData("speed", "kmh", "ms", 100, "27.7778")]
    [InlineData("data", "GiB", "B", 1, "1073741824")]
    public void Each_quantity_has_a_known_conversion(string quantity, string from, string to, double value, string expected) =>
        Assert.Equal(expected, Units.Format(Units.Convert(quantity, from, to, value)!.Value, En));

    [Fact]
    public void Converting_there_and_back_returns_the_same_number()
    {
        foreach (var quantity in Units.All)
        foreach (var from in quantity.Units)
        foreach (var to in quantity.Units)
        {
            var there = Units.Convert(quantity.Id, from.Id, to.Id, 300)!.Value;
            var back = Units.Convert(quantity.Id, to.Id, from.Id, there)!.Value;
            Assert.Equal(300, back, 6);
        }
    }

    [Theory]
    [InlineData("1,5", 1.5)]
    [InlineData("1.5", 1.5)]
    [InlineData(" -2,25 ", -2.25)]
    [InlineData("1.000,5", 1000.5)]
    [InlineData("1,000.5", 1000.5)]
    [InlineData("1.000.000", 1000000)]
    public void Input_accepts_comma_and_dot_as_decimal(string text, double expected) =>
        Assert.Equal(expected, Units.Parse(text));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("1,2,3")]
    [InlineData("1e400")]
    public void Invalid_input_reads_as_null(string text) => Assert.Null(Units.Parse(text));

    [Theory]
    [InlineData(0.000001, "0.000001")]
    [InlineData(0.0000005, "5E-07")]
    [InlineData(999999999999, "999999999999")]
    [InlineData(1234567, "1234567")]
    [InlineData(-123456789012, "-123456789012")]
    [InlineData(1e12, "1E+12")]
    [InlineData(-0.0, "0")]
    [InlineData(1234.5678, "1234.57")]
    [InlineData(10, "10")]
    [InlineData(0.1 + 0.2, "0.3")]
    public void Numbers_round_only_the_decimals_and_drop_trailing_zeros(double value, string expected) =>
        Assert.Equal(expected, Units.Format(value, En));

    [Fact]
    public void Portuguese_uses_a_comma_as_decimal_separator() =>
        Assert.Equal("1,5", Units.Format(1.5, Pt));

    [Theory]
    [InlineData("C", -273.16)]
    [InlineData("F", -459.7)]
    [InlineData("K", -1)]
    public void Temperatures_below_absolute_zero_have_no_result(string from, double value) =>
        Assert.Null(Units.Convert(Units.Temperature, from, "C", value));

    [Fact]
    public void Empty_or_invalid_text_shows_dots()
    {
        Assert.Equal(Units.Empty, Units.Show("length", "m", "km", "", En));
        Assert.Equal(Units.Empty, Units.Show("length", "m", "km", "x1", En));
        Assert.Equal(Units.Empty, Units.Show(Units.Temperature, "K", "C", "-1", En));
        Assert.Equal("1", Units.Show("length", "m", "km", "1000", En));
    }

    [Fact]
    public void Saved_text_restores_the_quantity_and_the_pair()
    {
        var (kind, from, to) = Units.Read("speed kmh mph");
        Assert.Equal("speed", kind.Id);
        Assert.Equal("kmh", from);
        Assert.Equal("mph", to);

        var fallback = Units.Read("bogus zz");
        Assert.Equal("length", fallback.Kind.Id);
        Assert.Equal("mm", fallback.From);
        Assert.Equal("cm", fallback.To);
    }
}
