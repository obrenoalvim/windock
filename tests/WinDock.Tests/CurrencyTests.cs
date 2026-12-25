using System.Globalization;
using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

public class CurrencyTests
{
    [Fact]
    public void Parse_compares_the_last_two_days_whatever_the_order()
    {
        var quote = Currency.Parse("""{"rates":{"2026-12-21":{"BRL":5.6755},"2026-12-18":{"BRL":5.6756}}}""", "BRL");
        Assert.Equal(5.6755, quote!.Rate);
        Assert.Equal(5.6756, quote.Previous);
        Assert.Equal(new DateOnly(2026, 12, 21), quote.Date);
    }

    [Fact]
    public void Parse_with_a_single_day_has_no_variation()
    {
        var quote = Currency.Parse("""{"rates":{"2026-12-21":{"BRL":5.6755}}}""", "BRL");
        Assert.Equal(5.6755, quote!.Rate);
        Assert.Null(quote.Previous);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("""{"rates":{}}""")]
    [InlineData("""{"rates":{"2026-12-21":{"EUR":5.1}}}""")]
    public void Parse_returns_null_for_an_invalid_or_empty_answer(string json) =>
        Assert.Null(Currency.Parse(json, "BRL"));

    [Fact]
    public void Amount_and_variation_follow_the_culture_and_the_decimals()
    {
        var pt = new CultureInfo("pt-BR");
        var en = new CultureInfo("en-US");
        Assert.Equal("5,68", CurrencyWidget.Amount(5.6756, pt));
        Assert.Equal("5.68", CurrencyWidget.Amount(5.6756, en));
        Assert.Equal("0,0064", CurrencyWidget.Amount(0.00643, pt));
        Assert.Equal("▲ +0,42%", CurrencyWidget.Variation(5.6755, 5.6516, pt));
        Assert.Equal("▼ -3.45%", CurrencyWidget.Variation(5.6, 5.8, en));
        Assert.Equal("• 0,00%", CurrencyWidget.Variation(5.6755, 5.6756, pt));
    }

    [Fact]
    public void Clicking_the_pair_swaps_it_and_saves()
    {
        var saved = 0;
        var spec = new WidgetSpec { Kind = WidgetSpec.Currency };
        spec.Set("to", 3);
        var currency = (CurrencyWidget)WidgetTile.Create("c", spec);
        currency.Edited += _ => saved++;

        currency.Click(DateTime.Now);

        Assert.Equal("BRL", currency.From);
        Assert.Equal("USD", currency.To);
        Assert.Equal(1, saved);
        Assert.Equal(2.0, spec.Get("from", 0));
        Assert.Equal(1.0, spec.Get("to", 0));
    }

    [Fact]
    public void Automatic_target_is_the_region_currency_when_listed_and_euro_otherwise()
    {
        Assert.Equal("BRL", Currency.AutoTarget("BRL"));
        Assert.Equal("EUR", Currency.AutoTarget("SEK"));
        Assert.Equal("EUR", Currency.AutoTarget(""));

        var currency = (CurrencyWidget)WidgetTile.Create("c", new WidgetSpec { Kind = WidgetSpec.Currency });
        Assert.Equal("USD", currency.From);
        Assert.Equal(Currency.AutoTarget(RegionInfo.CurrentRegion.ISOCurrencySymbol), currency.To);
    }

    [Fact]
    public void Equal_currencies_show_one_without_asking_the_network()
    {
        var spec = new WidgetSpec { Kind = WidgetSpec.Currency };
        spec.Set("to", 1);
        var currency = (CurrencyWidget)WidgetTile.Create("c", spec);

        currency.Tick(new DateTime(2026, 12, 21, 10, 0, 0));

        Assert.Equal("USD/USD", currency.Pair);
        Assert.Equal(1.0, currency.Service.Last!.Rate);
        Assert.False(currency.Stale);
    }
}
