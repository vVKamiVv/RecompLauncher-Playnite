using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Playnite.SDK;
using Playnite.SDK.Models;
using Playnite.SDK.Plugins;

namespace RecompLauncherLibrary
{
    /// <summary>Open RecompLauncher from Playnite's 3rd Party Clients menu.</summary>
    public class LauncherClient : LibraryClient
    {
        readonly RecompLauncherLibrary plugin;

        public LauncherClient(RecompLauncherLibrary plugin)
        {
            this.plugin = plugin;
        }

        public override string Icon => plugin.LibraryIcon;

        public override bool IsInstalled => plugin.Exe() != null;

        public override void Open()
        {
            var exe = plugin.Exe();
            if (exe == null)
            {
                plugin.NotFound();
                return;
            }
            Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe) });
        }
    }

    /// <summary>Download Metadata: the same details a game gets when it's first added.</summary>
    public class CatalogMetadata : LibraryMetadataProvider
    {
        readonly RecompLauncherLibrary plugin;

        public CatalogMetadata(RecompLauncherLibrary plugin)
        {
            this.plugin = plugin;
        }

        // shortcut: only installed and saved games are read, so one that's neither gets nothing; read the catalog by id if players ask for it.
        public override GameMetadata GetMetadata(Game game)
        {
            var entry = plugin.Entries()?.FirstOrDefault(e => e.Id == game.GameId);
            return entry == null ? new GameMetadata() : plugin.ToMetadata(entry);
        }
    }

    /// <summary>
    /// Game logos for themes, which read them from ExtraMetadata\games\&lt;Playnite's id&gt;\Logo.png
    /// (the Extra Metadata Loader add-on's place). A logo already there, the player's own included,
    /// is never replaced.
    /// </summary>
    static class Logos
    {
        static readonly ILogger log = LogManager.GetLogger();

        public static void Fill(RecompLauncherLibrary plugin)
        {
            var entries = plugin.Entries();
            if (entries == null)
                return;
            var logos = entries.Where(e => !string.IsNullOrEmpty(e.Logo)).GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First().Logo);
            var root = Path.Combine(plugin.PlayniteApi.Paths.ConfigurationPath, "ExtraMetadata", "games");
            var missing = plugin.PlayniteApi.Database.Games
                .Where(g => g.PluginId == plugin.Id && logos.ContainsKey(g.GameId))
                .Select(g => new { Folder = Path.Combine(root, g.Id.ToString()), From = logos[g.GameId] })
                .Where(x => !File.Exists(Path.Combine(x.Folder, "Logo.png")))
                .ToList();
            if (missing.Count == 0)
                return;
            Task.Run(() =>
            {
                foreach (var m in missing)
                    Save(m.From, m.Folder);
            });
        }

        /// <summary>From the player's own picture (a file) or the catalog's (a web address).</summary>
        static void Save(string from, string folder)
        {
            var target = Path.Combine(folder, "Logo.png");
            var part = target + ".part";
            try
            {
                Directory.CreateDirectory(folder);
                if (File.Exists(from))
                {
                    File.Copy(from, part, true);
                }
                else
                {
                    ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                    using (var web = new WebClient())
                        web.DownloadFile(from, part);
                }
                // Whole or not at all: a theme never reads half a picture.
                File.Move(part, target);
            }
            catch (Exception e)
            {
                log.Warn(e, "RecompLauncher: couldn't save the logo from " + from);
                try { File.Delete(part); } catch (Exception) { }
            }
        }
    }
}
