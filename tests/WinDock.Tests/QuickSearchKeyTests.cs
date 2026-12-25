using WinDock.Models;
using WinDock.Services;

namespace WinDock.Tests;

[Collection("Language")]
public class QuickSearchKeyTests
{
    [Fact]
    public void Usage_keys_do_not_change_with_the_language()
    {
        var program = new CatalogEntry("Editor", Catalog.Programs, null, () => new PinItem());
        var store = new CatalogEntry("Editor", Catalog.Store, null, () => new PinItem());
        (string Label, string Key)[] Entries() =>
            [QuickSearch.EnvironmentEntry("Trabalho"), QuickSearch.ProgramEntry(program), QuickSearch.ProgramEntry(store)];
        try
        {
            Loc.Instance.Set(Loc.English);
            var english = Entries();
            Loc.Instance.Set(Loc.Portuguese);
            var portuguese = Entries();

            Assert.Equal(english.Select(e => e.Key), portuguese.Select(e => e.Key));
            Assert.All(english.Zip(portuguese), pair => Assert.NotEqual(pair.First.Label, pair.Second.Label));
        }
        finally
        {
            Loc.Instance.Set(Loc.English);
        }
    }
}
