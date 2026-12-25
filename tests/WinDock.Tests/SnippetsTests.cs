using WinDock.ViewModels;

namespace WinDock.Tests;

public class SnippetsTests
{
    [Fact]
    public void Snippets_survive_a_round_trip_with_their_line_breaks()
    {
        var items = new[] { new SnippetItem("Endereço", "Rua das Flores, 10\nSão Paulo"), new SnippetItem("", "oi") };
        Assert.Equal(items, SnippetsWidget.Parse(SnippetsWidget.Format(items)));
        Assert.Null(SnippetsWidget.Format([]));
    }

    [Fact]
    public void Thirty_items_of_4000_characters_fit_and_more_do_not()
    {
        Assert.True(SnippetsWidget.Fits(Enumerable.Range(0, 30).Select(_ => new SnippetItem("", "x"))));
        Assert.False(SnippetsWidget.Fits(Enumerable.Range(0, 31).Select(_ => new SnippetItem("", "x"))));
        Assert.True(SnippetsWidget.Fits([new SnippetItem("", new string('a', 4000))]));
        Assert.False(SnippetsWidget.Fits([new SnippetItem("", new string('a', 4001))]));
    }

    [Fact]
    public void Parse_stops_at_the_limits_and_drops_texts_over_them()
    {
        var many = SnippetsWidget.Format(Enumerable.Range(0, 31).Select(i => new SnippetItem($"n{i}", "x")));
        Assert.Equal(30, SnippetsWidget.Parse(many).Count);
        var tooLong = SnippetsWidget.Format([new SnippetItem("", new string('a', 4001)), new SnippetItem("", "ok")]);
        Assert.Equal([new SnippetItem("", "ok")], SnippetsWidget.Parse(tooLong));
    }

    [Theory]
    [InlineData("não é json")]
    [InlineData("[{\"name\":\"a\"")]
    [InlineData("")]
    [InlineData(null)]
    public void Invalid_json_reads_as_an_empty_list(string? text) => Assert.Empty(SnippetsWidget.Parse(text));

    [Fact]
    public void A_null_name_reads_as_empty()
    {
        var item = Assert.Single(SnippetsWidget.Parse("[{\"name\":null,\"text\":\"x\"}]"));
        Assert.Equal("", item.Name);
        Assert.Equal("x", SnippetsWidget.Label(item));
    }

    [Fact]
    public void Label_is_the_name_or_the_first_line_of_the_text_when_the_name_is_empty()
    {
        Assert.Equal("Resposta padrão", SnippetsWidget.Label(new SnippetItem("Resposta padrão", "Olá,\nobrigado")));
        Assert.Equal("Olá,", SnippetsWidget.Label(new SnippetItem("   ", "Olá,\nobrigado")));
        Assert.Equal("Olá,", SnippetsWidget.Label(SnippetsWidget.Parse("[{\"text\":\"Olá,\\nobrigado\"}]")[0]));
    }
}
