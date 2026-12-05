using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace RecompLauncherLibrary
{
    // The parts of RecompLauncher's files this add-on reads. Names match the JSON keys.
    public class About { public string name { get; set; } public string developer { get; set; } public string publisher { get; set; } public string released { get; set; } public string url { get; set; } }
    public class SubGame { public string id { get; set; } public string name { get; set; } public string cover { get; set; } public string hero { get; set; } public string icon { get; set; } public string logo { get; set; } public About about { get; set; } }
    public class Played { public long played_secs { get; set; } public long last_played { get; set; } }
    public class ReleaseFile { public List<SubGame> games { get; set; } }
    public class Installed
    {
        public string id { get; set; }
        public string name { get; set; }
        public string path { get; set; }
        public long played_secs { get; set; }
        public long last_played { get; set; }
        public Dictionary<string, Played> games { get; set; }
        public ReleaseFile release_file { get; set; }
        public string cover_file { get; set; }
        public string hero_file { get; set; }
        public string icon_file { get; set; }
        public string logo_file { get; set; }
    }
    /// <summary>The recomps saved to the library but not installed: id to when it was saved.</summary>
    public class Ui { public Dictionary<string, long> saved { get; set; } }
    public class LauncherSettings { public Ui ui { get; set; } }
    public class LibraryFile { public Dictionary<string, Installed> installed { get; set; } public LauncherSettings settings { get; set; } }
    public class CatalogApp
    {
        public string id { get; set; }
        public string name { get; set; }
        public string cover { get; set; }
        public string hero { get; set; }
        public string icon { get; set; }
        public string logo { get; set; }
        public string blurb { get; set; }
        public string repo { get; set; }
        public About about { get; set; }
        public List<SubGame> games { get; set; }
    }
    public class Catalog { public List<CatalogApp> apps { get; set; } }

    /// <summary>One game for Playnite: a recomp, or one game of a recomp that carries several.</summary>
    public class Entry
    {
        public string Id, Name, Folder, Cover, Background, Icon, Logo, Description;
        /// <summary>False for a recomp the player saved in RecompLauncher without installing it.</summary>
        public bool Installed;
        /// <summary>The original game's name, from the catalog ("The Legend of Zelda: Majora's Mask" for 2 Ship 2 Harkinian). Empty when unknown.</summary>
        public string Original;
        public long PlayedSecs, LastPlayed;
        /// <summary>The original game's, from the catalog: companies as the catalog lists them, the date as yyyy-MM-dd.</summary>
        public string Developer, Publisher, Released;
        /// <summary>Its page on recomplauncher.com, its project on GitHub, and the original game on IGDB. Empty when unknown.</summary>
        public string Website, GitHub, Igdb;
    }

    public static class RecompLauncher
    {
        /// <summary>RecompLauncher's program: the one the player picked (a portable copy), else the installed one. Null when there's neither.</summary>
        public static string FindExe(string chosen)
        {
#if DEBUG
            // Test builds only: a stand-in launcher, so trying the add-on never starts the real one.
            var forced = Environment.GetEnvironmentVariable("RL_TEST_EXE");
            if (!string.IsNullOrEmpty(forced))
                return forced;
#endif
            if (!string.IsNullOrEmpty(chosen) && File.Exists(chosen))
                return chosen;
            foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
            {
                using (var key = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\RecompLauncher"))
                {
                    var exe = (key?.GetValue("DisplayIcon") as string)?.Trim('"');
                    if (!string.IsNullOrEmpty(exe) && File.Exists(exe))
                        return exe;
                }
            }
            var usual = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RecompLauncher", "recomplauncher.exe");
            return File.Exists(usual) ? usual : null;
        }

        /// <summary>The launcher's data folder: "data" beside a portable launcher, else the usual one (data_dir_early in lib.rs).</summary>
        public static string DataDir(string exe)
        {
#if DEBUG
            // Test builds only: made-up data, so trying the add-on never reads the player's real library.
            var forced = Environment.GetEnvironmentVariable("RL_TEST_DATA");
            if (!string.IsNullOrEmpty(forced))
                return forced;
#endif
            var dir = exe == null ? null : Path.GetDirectoryName(exe);
            var portable = dir != null && (File.Exists(Path.Combine(dir, "portable")) || File.Exists(Path.Combine(dir, "portable.txt")));
            if (portable)
                return Path.Combine(dir, "data");
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "com.recomplauncher.app");
        }

        /// <summary>The ids Play takes as the launcher's own --play.</summary>
        public static string PlayArgs(string id) => "--play \"" + id + "\"";

        /// <summary>A game link, which opens that recomp's page in the launcher (link_game in lib.rs), started or already running.</summary>
        public static string PageArgs(string id) => "\"recomplauncher://game/" + RecompOf(id) + "\"";

        /// <summary>The recomp a game belongs to: the page is the recomp's, not one of its games'.</summary>
        // shortcut: a recomp id that has "--" in it would be cut, as games::split cuts it; none in the catalog do.
        public static string RecompOf(string id)
        {
            var cut = id.LastIndexOf("--", StringComparison.Ordinal);
            return cut > 0 ? id.Substring(0, cut) : id;
        }

        /// <summary>
        /// The installed games, then the saved ones (Installed false). Null when library.json can't be
        /// read, so nothing is marked uninstalled by mistake.
        /// </summary>
        public static List<Entry> Read(string dataDir)
        {
            var lib = Load<LibraryFile>(Path.Combine(dataDir, "library.json"));
            if (lib == null)
                return null;
            var entries = new List<Entry>();
            var installed = lib.installed ?? new Dictionary<string, Installed>();

            // The catalog is only for pictures and words: without it the installed games still list.
            var catalog = Load<Catalog>(Path.Combine(dataDir, "cache", "pc-catalog.json"));
            var apps = (catalog?.apps ?? new List<CatalogApp>()).Where(a => !string.IsNullOrEmpty(a.id)).GroupBy(a => a.id).ToDictionary(g => g.Key, g => g.First());

            // A saved recomp is known only by its id: the catalog gives the rest, so one it doesn't list is left out.
            var saved = (lib.settings?.ui?.saved?.Keys ?? Enumerable.Empty<string>())
                .Where(id => !installed.ContainsKey(id) && apps.ContainsKey(id))
                .Select(id => new Installed { id = id, name = First(apps[id].name, id) });

            foreach (var g in installed.Values.Concat(saved))
            {
                apps.TryGetValue(g.id, out var app);
                var here = installed.ContainsKey(g.id);
                var recomp = new Entry
                {
                    Id = g.id,
                    Name = g.name,
                    Installed = here,
                    Original = app?.about?.name,
                    Folder = g.path,
                    PlayedSecs = g.played_secs,
                    LastPlayed = g.last_played,
                    Cover = First(g.cover_file, app?.cover),
                    Background = First(g.hero_file, app?.hero),
                    Icon = First(g.icon_file, app?.icon),
                    Logo = First(g.logo_file, app?.logo),
                    Description = app?.blurb,
                    Developer = app?.about?.developer,
                    Publisher = app?.about?.publisher,
                    Released = app?.about?.released,
                    // Only a catalog recomp has a page; the player's own folders don't.
                    Website = app == null ? null : "https://recomplauncher.com/game/" + g.id,
                    GitHub = string.IsNullOrEmpty(app?.repo) ? null : "https://github.com/" + app.repo.Trim('/'),
                    Igdb = app?.about?.url,
                };
                // As games::of: the developer's own list wins, and fewer than two games is just the recomp.
                var subs = (g.release_file?.games?.Count ?? 0) >= 2 ? g.release_file.games : app?.games;
                if (subs == null || subs.Count < 2)
                {
                    entries.Add(recomp);
                    continue;
                }
                foreach (var s in subs.Where(s => !string.IsNullOrEmpty(s.id)))
                {
                    Played played = null;
                    g.games?.TryGetValue(s.id, out played);
                    entries.Add(new Entry
                    {
                        Id = g.id + "--" + s.id,
                        Name = First(s.name, s.id),
                        Installed = here,
                        Original = First(s.about?.name, s.name),
                        Folder = g.path,
                        PlayedSecs = played?.played_secs ?? 0,
                        LastPlayed = played?.last_played ?? 0,
                        Cover = First(s.cover, recomp.Cover),
                        Background = First(s.hero, recomp.Background),
                        Icon = First(s.icon, recomp.Icon),
                        Logo = First(s.logo, recomp.Logo),
                        Description = recomp.Description,
                        // Each game of a series is its own original game.
                        Developer = s.about != null ? s.about.developer : recomp.Developer,
                        Publisher = s.about != null ? s.about.publisher : recomp.Publisher,
                        Released = s.about != null ? s.about.released : recomp.Released,
                        Website = recomp.Website,
                        GitHub = recomp.GitHub,
                        Igdb = s.about != null ? s.about.url : recomp.Igdb,
                    });
                }
            }
            return entries;
        }

        static string First(params string[] values) => values.FirstOrDefault(v => !string.IsNullOrEmpty(v));

        static readonly string[] CompanyEnds = { "inc", "inc.", "ltd", "ltd.", "llc", "co", "co.", "corp", "corp.", "s.a.", "gmbh", "plc" };

        /// <summary>
        /// The companies in a catalog list ("Nintendo, Gradiente"). A comma inside a name, as in
        /// "MicroProse Software, Inc.", keeps that part with the name before it.
        /// </summary>
        public static List<string> Companies(string list)
        {
            var names = new List<string>();
            foreach (var part in (list ?? "").Split(','))
            {
                var name = part.Trim();
                if (name.Length == 0)
                    continue;
                if (names.Count > 0 && CompanyEnds.Contains(name.ToLowerInvariant()))
                    names[names.Count - 1] += ", " + name;
                else
                    names.Add(name);
            }
            return names;
        }

        static T Load<T>(string file) where T : class
        {
            // The launcher may be writing it as it's read: a short wait and another try get the whole file.
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    // Shared rather than locked, so the launcher can keep writing it.
                    using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var reader = new StreamReader(stream))
                        return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<T>(reader.ReadToEnd());
                }
                catch (FileNotFoundException)
                {
                    return null;
                }
                catch (DirectoryNotFoundException)
                {
                    return null;
                }
                catch (Exception) when (attempt < 3)
                {
                    System.Threading.Thread.Sleep(250);
                }
                catch (Exception)
                {
                    return null;
                }
            }
        }
    }
}
