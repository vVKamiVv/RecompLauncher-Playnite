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
