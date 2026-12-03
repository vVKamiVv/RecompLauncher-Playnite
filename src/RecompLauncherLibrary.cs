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

        public RecompLauncherLibrary(IPlayniteAPI api) : base(api)
        {
            Properties = new LibraryPluginProperties { HasSettings = false };
        }

        public override IEnumerable<GameMetadata> GetGames(LibraryGetGamesArgs args)
        {
            var entries = RecompLauncher.Read(RecompLauncher.DataDir(RecompLauncher.FindExe()));
            if (entries == null)
                return Enumerable.Empty<GameMetadata>();
            MarkRemoved(entries);
            return entries.Select(ToMetadata).ToList();
        }

        public override IEnumerable<PlayController> GetPlayActions(GetPlayActionsArgs args)
        {
            if (args.Game.PluginId != Id)
                yield break;
            var exe = RecompLauncher.FindExe();
            if (exe == null)
            {
                PlayniteApi.Dialogs.ShowErrorMessage("RecompLauncher isn't installed.", "RecompLauncher");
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

        GameMetadata ToMetadata(Entry e)
        {
            return new GameMetadata
            {
                GameId = e.Id,
                Name = e.Name,
                Source = new MetadataNameProperty("RecompLauncher"),
                Platforms = new HashSet<MetadataProperty> { new MetadataSpecProperty("pc_windows") },
                InstallDirectory = e.Folder,
                IsInstalled = true,
                Playtime = (ulong)Math.Max(0, e.PlayedSecs),
                LastActivity = e.LastPlayed > 0 ? DateTimeOffset.FromUnixTimeSeconds(e.LastPlayed).LocalDateTime : (DateTime?)null,
                Description = e.Description,
                CoverImage = Picture(e.Cover),
                BackgroundImage = Picture(e.Background),
                Icon = Picture(e.Icon),
            };
        }

        static MetadataFile Picture(string pathOrUrl) => string.IsNullOrEmpty(pathOrUrl) ? null : new MetadataFile(pathOrUrl);

        /// <summary>Games uninstalled in RecompLauncher since the last update show as not installed.</summary>
        void MarkRemoved(List<Entry> entries)
        {
            var ids = new HashSet<string>(entries.Select(e => e.Id));
            var gone = PlayniteApi.Database.Games.Where(g => g.PluginId == Id && g.IsInstalled && !ids.Contains(g.GameId)).ToList();
            using (PlayniteApi.Database.BufferedUpdate())
            {
                foreach (var g in gone)
                {
                    g.IsInstalled = false;
                    PlayniteApi.Database.Games.Update(g);
                }
            }
        }
    }
}
