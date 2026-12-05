using System;
using System.IO;
using System.Linq;
using RecompLauncherLibrary;
using Xunit;

public class ReadTests : IDisposable
{
    readonly string dir = Path.Combine(Path.GetTempPath(), "rl-playnite-" + Guid.NewGuid().ToString("N"));

    public ReadTests()
    {
        Directory.CreateDirectory(Path.Combine(dir, "cache"));
    }

    public void Dispose() => Directory.Delete(dir, true);

    void Write(string name, string json) => File.WriteAllText(Path.Combine(dir, name), json.Replace('\'', '"'));

    [Fact]
    public void MissingLibraryIsNull()
    {
        Assert.Null(RecompLauncher.Read(dir));
    }

    [Fact]
    public void BrokenLibraryIsNull()
    {
        Write("library.json", "{ not json");
        Assert.Null(RecompLauncher.Read(dir));
    }

    [Fact]
    public void OneRecompTakesCatalogArtAndPlayTime()
    {
        Write("library.json", "{'format':3,'installed':{'zelda64recomp':{'id':'zelda64recomp','name':'Zelda 64: Recompiled','tag':'v1.2.2','path':'D:\\\\Games\\\\Zelda','played_secs':3600,'last_played':1764000000,'settings_we_ignore':{'x':1}}},'settings':{}}");
        Write("cache/pc-catalog.json", "{'apps':[{'id':'zelda64recomp','cover':'https://example.com/c.jpg','hero':'https://example.com/h.jpg','icon':'https://example.com/i.png','blurb':'Words.','about':{'genres':['Adventure']}}]}");

        var e = Assert.Single(RecompLauncher.Read(dir));
        Assert.Equal("zelda64recomp", e.Id);
        Assert.Equal(@"D:\Games\Zelda", e.Folder);
        Assert.Equal(3600, e.PlayedSecs);
        Assert.Equal(1764000000, e.LastPlayed);
        Assert.Equal("https://example.com/c.jpg", e.Cover);
        Assert.Equal("Words.", e.Description);
    }

    [Fact]
    public void PlayersOwnCoverWinsOverCatalog()
    {
        Write("library.json", "{'installed':{'a':{'id':'a','name':'A','path':'C:\\\\a','cover_file':'C:\\\\covers\\\\a.png'}}}");
        Write("cache/pc-catalog.json", "{'apps':[{'id':'a','cover':'https://example.com/c.jpg'}]}");

        Assert.Equal(@"C:\covers\a.png", Assert.Single(RecompLauncher.Read(dir)).Cover);
    }

    [Fact]
    public void NoCatalogStillListsGames()
    {
        Write("library.json", "{'installed':{'a':{'id':'a','name':'A','path':'C:\\\\a'}}}");

        Assert.Equal("A", Assert.Single(RecompLauncher.Read(dir)).Name);
    }

    [Fact]
    public void SeveralGamesEachGetTheirOwnId()
    {
        Write("library.json", "{'installed':{'cogbox':{'id':'cogbox','name':'Cogbox','path':'C:\\\\c','games':{'gow2':{'played_secs':50,'last_played':10}},'release_file':{'games':[{'id':'gow2','name':'God of War II'},{'id':'gow3','name':'God of War III'}]}}}}");

        var games = RecompLauncher.Read(dir);
        Assert.Equal(new[] { "cogbox--gow2", "cogbox--gow3" }, games.Select(g => g.Id));
        Assert.Equal(50, games[0].PlayedSecs);
        Assert.Equal(0, games[1].PlayedSecs);
    }

    [Fact]
    public void OneListedGameIsJustTheRecomp()
    {
        Write("library.json", "{'installed':{'r':{'id':'r','name':'R','path':'C:\\\\r','release_file':{'games':[{'id':'only','name':'Only'}]}}}}");

        Assert.Equal("r", Assert.Single(RecompLauncher.Read(dir)).Id);
    }

    [Fact]
    public void PortableLauncherKeepsDataBesideIt()
    {
        File.WriteAllText(Path.Combine(dir, "portable"), "");

        Assert.Equal(Path.Combine(dir, "data"), RecompLauncher.DataDir(Path.Combine(dir, "recomplauncher.exe")));
    }

    [Fact]
    public void CatalogGivesTheOriginalGamesDetailsAndLinks()
    {
        Write("library.json", "{'installed':{'z':{'id':'z','name':'Z','path':'C:\\\\z'}}}");
        Write("cache/pc-catalog.json", "{'apps':[{'id':'z','repo':'Zelda64Recomp/Zelda64Recomp','logo':'https://example.com/l.png','about':{'developer':'Nintendo EAD','publisher':'Nintendo, Gradiente','released':'2000-04-27','url':'https://www.igdb.com/games/mm','genres':['Adventure'],'igdb':1030}}]}");

        var e = Assert.Single(RecompLauncher.Read(dir));
        Assert.Equal("Nintendo, Gradiente", e.Publisher);
        Assert.Equal("2000-04-27", e.Released);
        Assert.Equal("https://recomplauncher.com/game/z", e.Website);
        Assert.Equal("https://github.com/Zelda64Recomp/Zelda64Recomp", e.GitHub);
        Assert.Equal("https://www.igdb.com/games/mm", e.Igdb);
        Assert.Equal("https://example.com/l.png", e.Logo);
    }

    [Fact]
    public void PlayersOwnFolderHasNoWebsitePage()
    {
        Write("library.json", "{'installed':{'local-x':{'id':'local-x','name':'X','path':'C:\\\\x'}}}");

        Assert.Null(Assert.Single(RecompLauncher.Read(dir)).Website);
    }

    [Fact]
    public void EachGameOfARecompHasItsOwnOriginal()
    {
        Write("library.json", "{'installed':{'s':{'id':'s','name':'S','path':'C:\\\\s'}}}");
        Write("cache/pc-catalog.json", "{'apps':[{'id':'s','about':{'developer':'Series Dev'},'games':[{'id':'a','name':'A','about':{'developer':'Dev A','released':'1998-01-01'}},{'id':'b','name':'B'}]}]}");

        var games = RecompLauncher.Read(dir);
        Assert.Equal("Dev A", games[0].Developer);
        Assert.Equal("1998-01-01", games[0].Released);
        Assert.Equal("Series Dev", games[1].Developer);
    }

    [Fact]
    public void SavedGamesComeAfterInstalledOnesAsNotInstalled()
    {
        Write("library.json", "{'installed':{'z':{'id':'z','name':'Z','path':'C:\\\\z'}},'settings':{'ui':{'saved':{'z':1,'soh':2,'athelas':3,'gone':4}}}}");
        Write("cache/pc-catalog.json", "{'apps':[{'id':'z'},{'id':'soh','name':'Ship of Harkinian','cover':'https://example.com/c.jpg'},{'id':'athelas','name':'Athelas','games':[{'id':'fotr','name':'Fellowship'},{'id':'ttt','name':'Two Towers'}]}]}");

        var games = RecompLauncher.Read(dir);
        Assert.Equal(new[] { "z", "soh", "athelas--fotr", "athelas--ttt" }, games.Select(g => g.Id));
        Assert.Equal(new[] { true, false, false, false }, games.Select(g => g.Installed));
        Assert.Equal("Ship of Harkinian", games[1].Name);
        Assert.Null(games[1].Folder);
        Assert.Equal("https://example.com/c.jpg", games[1].Cover);
    }

    [Fact]
    public void SavedGamesWithoutAnInstalledOneStillList()
    {
        Write("library.json", "{'settings':{'ui':{'saved':{'soh':2}}}}");
        Write("cache/pc-catalog.json", "{'apps':[{'id':'soh','name':'Ship of Harkinian'}]}");

        Assert.False(Assert.Single(RecompLauncher.Read(dir)).Installed);
    }

    [Fact]
    public void OriginalNameComesFromTheCatalog()
    {
        Write("library.json", "{'installed':{'soh':{'id':'soh','name':'Ship of Harkinian','path':'C:\\\\s'},'athelas':{'id':'athelas','name':'Athelas','path':'C:\\\\a'},'mine':{'id':'mine','name':'Mine','path':'C:\\\\m'}}}");
        Write("cache/pc-catalog.json", "{'apps':[{'id':'soh','about':{'name':'The Legend of Zelda: Ocarina of Time'}},{'id':'athelas','games':[{'id':'fotr','name':'Fellowship','about':{'name':'The Lord of the Rings: The Fellowship of the Ring'}},{'id':'ttt','name':'Two Towers'}]}]}");

        var games = RecompLauncher.Read(dir).ToDictionary(g => g.Id, g => g.Original);
        Assert.Equal("The Legend of Zelda: Ocarina of Time", games["soh"]);
        Assert.Equal("The Lord of the Rings: The Fellowship of the Ring", games["athelas--fotr"]);
        Assert.Equal("Two Towers", games["athelas--ttt"]);
        Assert.Null(games["mine"]);
    }

    [Fact]
    public void CompaniesSplitOnCommas()
    {
        Assert.Equal(new[] { "Nintendo", "Gradiente" }, RecompLauncher.Companies("Nintendo, Gradiente"));
    }

    [Fact]
    public void CompanyEndingsStayWithTheirName()
    {
        Assert.Equal(new[] { "MicroProse Software, Inc.", "2K Games" }, RecompLauncher.Companies("MicroProse Software, Inc., 2K Games"));
        Assert.Equal(new[] { "Square Enix Co., Ltd." }, RecompLauncher.Companies("Square Enix Co., Ltd."));
    }

    [Fact]
    public void NoCompaniesIsEmpty()
    {
        Assert.Empty(RecompLauncher.Companies(null));
    }

    [Fact]
    public void PickedPortableLauncherWins()
    {
        var exe = Path.Combine(dir, "recomplauncher.exe");
        File.WriteAllText(exe, "");

        Assert.Equal(exe, RecompLauncher.FindExe(exe));
    }

    [Fact]
    public void PickedLauncherThatIsGoneIsIgnored()
    {
        Assert.NotEqual(Path.Combine(dir, "gone.exe"), RecompLauncher.FindExe(Path.Combine(dir, "gone.exe")));
    }

    [Fact]
    public void PageOfOneGameIsItsRecomps()
    {
        Assert.Equal("\"recomplauncher://game/cogbox\"", RecompLauncher.PageArgs("cogbox--gow2"));
        Assert.Equal("\"recomplauncher://game/zelda64recomp\"", RecompLauncher.PageArgs("zelda64recomp"));
    }

    [Fact]
    public void PlayArgsMatchTheLaunchersOwn()
    {
        Assert.Equal("--play \"cogbox--gow2\"", RecompLauncher.PlayArgs("cogbox--gow2"));
    }
}
