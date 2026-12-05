using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Playnite.SDK;
using Playnite.SDK.Models;
using Playnite.SDK.Plugins;

namespace RecompLauncherLibrary
{
    /// <summary>Lists the recomps installed in RecompLauncher and plays them through it.</summary>
    public class RecompLauncherLibrary : LibraryPlugin
    {
        public override Guid Id { get; } = Guid.Parse("677ddeaa-117c-4158-aa28-da8cda108795");
        public override string Name => "RecompLauncher";
        public override string LibraryIcon { get; } = Path.Combine(Path.GetDirectoryName(typeof(RecompLauncherLibrary).Assembly.Location), "icon.png");

        public Settings Saved;
        SettingsModel settingsModel;

        /// <summary>RecompLauncher in Playnite's 3rd Party Clients menu.</summary>
        public override LibraryClient Client { get; }

        public RecompLauncherLibrary(IPlayniteAPI api) : base(api)
        {
            Properties = new LibraryPluginProperties { HasSettings = true };
            Saved = LoadPluginSettings<Settings>() ?? new Settings();
            Client = new LauncherClient(this);
        }

        public override LibraryMetadataProvider GetMetadataDownloader() => new CatalogMetadata(this);

        public override void OnLibraryUpdated(Playnite.SDK.Events.OnLibraryUpdatedEventArgs args)
        {
            Logos.Fill(this);
        }

        public override ISettings GetSettings(bool firstRunSettings) => settingsModel = new SettingsModel(this);

        public override System.Windows.Controls.UserControl GetSettingsView(bool firstRunView) => (settingsModel ?? new SettingsModel(this)).View();

        public string Exe() => RecompLauncher.FindExe(Saved.LauncherPath);

        public List<Entry> Entries() => RecompLauncher.Read(RecompLauncher.DataDir(Exe()));

        public void NotFound()
        {
            PlayniteApi.Dialogs.ShowErrorMessage("RecompLauncher wasn't found. Install it, or pick a portable copy in this add-on's settings.", "RecompLauncher");
        }

        public override IEnumerable<GameMetadata> GetGames(LibraryGetGamesArgs args)
        {
            var entries = Entries();
            if (entries == null)
                return Enumerable.Empty<GameMetadata>();
            Sync(entries, null);
            return entries.Where(e => e.Installed || Saved.ImportSaved).Select(ToMetadata).ToList();
        }

        // Checked before Playnite starts the action: an uninstall can't be called off once it has.
        public override IEnumerable<InstallController> GetInstallActions(GetInstallActionsArgs args)
        {
            if (args.Game.PluginId != Id)
                yield break;
            var exe = Exe();
            if (exe == null)
            {
                NotFound();
                yield break;
            }
            yield return new InstallInLauncher(args.Game, this, exe);
        }

        public override IEnumerable<UninstallController> GetUninstallActions(GetUninstallActionsArgs args)
        {
            if (args.Game.PluginId != Id)
                yield break;
            var exe = Exe();
            if (exe == null)
            {
                NotFound();
                yield break;
            }
            yield return new UninstallInLauncher(args.Game, this, exe);
        }

        public override IEnumerable<PlayController> GetPlayActions(GetPlayActionsArgs args)
        {
            if (args.Game.PluginId != Id)
                yield break;
            var exe = Exe();
            if (exe == null)
            {
                NotFound();
                yield break;
            }
            // --play stays open until the game closes (wait_for_play in lib.rs) while a second copy
            // becomes or reaches the launcher window, so only the process Playnite started is tracked.
            yield return new AutomaticPlayController(args.Game)
            {
                Name = "Play",
                Type = AutomaticPlayActionType.File,
                Path = exe,
                Arguments = RecompLauncher.PlayArgs(args.Game.GameId),
                WorkingDir = Path.GetDirectoryName(exe),
                TrackingMode = TrackingMode.OriginalProcess,
            };
        }

        public GameMetadata ToMetadata(Entry e)
        {
            var links = new List<Link>();
            if (!string.IsNullOrEmpty(e.Website))
                links.Add(new Link("RecompLauncher", e.Website));
            if (!string.IsNullOrEmpty(e.GitHub))
                links.Add(new Link("GitHub", e.GitHub));
            if (!string.IsNullOrEmpty(e.Igdb))
                links.Add(new Link("IGDB", e.Igdb));
            var released = DateTime.TryParseExact(e.Released ?? "", "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var day)
                ? new ReleaseDate(day)
                : (ReleaseDate?)null;
            return new GameMetadata
            {
                Developers = Names(e.Developer),
                Publishers = Names(e.Publisher),
                ReleaseDate = released,
                Links = links,
                GameId = e.Id,
                Name = Saved.OriginalNames && !string.IsNullOrEmpty(e.Original) ? e.Original : e.Name,
                Source = new MetadataNameProperty("RecompLauncher"),
                Platforms = new HashSet<MetadataProperty> { new MetadataSpecProperty("pc_windows") },
                InstallDirectory = e.Folder,
                IsInstalled = e.Installed,
                Playtime = (ulong)Math.Max(0, e.PlayedSecs),
                LastActivity = e.LastPlayed > 0 ? DateTimeOffset.FromUnixTimeSeconds(e.LastPlayed).LocalDateTime : (DateTime?)null,
                Description = e.Description,
                CoverImage = Picture(e.Cover),
                BackgroundImage = Picture(e.Background),
                Icon = Picture(e.Icon),
            };
        }

        static MetadataFile Picture(string pathOrUrl) => string.IsNullOrEmpty(pathOrUrl) ? null : new MetadataFile(pathOrUrl);

        static HashSet<MetadataProperty> Names(string list)
        {
            var names = RecompLauncher.Companies(list);
            return names.Count == 0 ? null : new HashSet<MetadataProperty>(names.Select(n => (MetadataProperty)new MetadataNameProperty(n)));
        }

        /// <summary>
        /// Playnite's games show what RecompLauncher has installed: a game uninstalled there (or its
        /// recomp's other games, installed or uninstalled together) follows without a library update.
        /// `skip` is the game an install or uninstall just reported itself.
        /// </summary>
        public void Sync(List<Entry> entries, string skip)
        {
            var here = entries.Where(e => e.Installed).GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First());
            var changed = PlayniteApi.Database.Games
                .Where(g => g.PluginId == Id && g.GameId != skip && !g.IsInstalling && !g.IsUninstalling && g.IsInstalled != here.ContainsKey(g.GameId))
                .ToList();
            using (PlayniteApi.Database.BufferedUpdate())
            {
                foreach (var g in changed)
                {
                    g.IsInstalled = here.TryGetValue(g.GameId, out var e);
                    if (e != null)
                        g.InstallDirectory = e.Folder;
                    PlayniteApi.Database.Games.Update(g);
                }
            }
        }
    }
}
