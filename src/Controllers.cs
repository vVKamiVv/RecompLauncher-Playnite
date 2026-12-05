using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Playnite.SDK.Models;
using Playnite.SDK.Plugins;

namespace RecompLauncherLibrary
{
    // RecompLauncher has no command that installs or uninstalls without the player, so both open the
    // game's page there and wait for the library to show the player's choice.

    static class Page
    {
        public static void Open(Game game, string exe)
        {
            Process.Start(new ProcessStartInfo(exe, RecompLauncher.PageArgs(game.GameId)) { WorkingDirectory = Path.GetDirectoryName(exe) });
        }

        public static bool LauncherRunning(string exe) => Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)).Length > 0;
    }

    public class InstallInLauncher : InstallController
    {
        readonly RecompLauncherLibrary plugin;
        readonly string exe;
        readonly CancellationTokenSource stop = new CancellationTokenSource();

        public InstallInLauncher(Game game, RecompLauncherLibrary plugin, string exe) : base(game)
        {
            this.plugin = plugin;
            this.exe = exe;
            Name = "Install in RecompLauncher";
        }

        public override void Install(InstallActionArgs args)
        {
            Page.Open(Game, exe);
            var started = DateTime.Now;
            Task.Run(() =>
            {
                while (!stop.Token.WaitHandle.WaitOne(2000))
                {
                    var entries = plugin.Entries();
                    var mine = entries?.FirstOrDefault(e => e.Id == Game.GameId && e.Installed);
                    if (mine != null)
                    {
                        InvokeOnInstalled(new GameInstalledEventArgs(new GameInstallationData { InstallDirectory = mine.Folder }));
                        plugin.Sync(entries, Game.GameId);
                        return;
                    }
                    // The player closed RecompLauncher without installing it. The first moments are
                    // left alone: the launcher may still be starting.
                    if (DateTime.Now - started > TimeSpan.FromSeconds(30) && !Page.LauncherRunning(exe))
                    {
                        InvokeOnInstallationCancelled(new GameInstallationCancelledEventArgs());
                        return;
                    }
                }
            });
        }

        public override void Dispose()
        {
            stop.Cancel();
            base.Dispose();
        }
    }

    public class UninstallInLauncher : UninstallController
    {
        readonly RecompLauncherLibrary plugin;
        readonly string exe;
        readonly CancellationTokenSource stop = new CancellationTokenSource();

        public UninstallInLauncher(Game game, RecompLauncherLibrary plugin, string exe) : base(game)
        {
            this.plugin = plugin;
            this.exe = exe;
            Name = "Uninstall in RecompLauncher";
        }

        // Playnite can't call an uninstall off, so this waits until the game is gone or Playnite closes.
        public override void Uninstall(UninstallActionArgs args)
        {
            Page.Open(Game, exe);
            Task.Run(() =>
            {
                while (!stop.Token.WaitHandle.WaitOne(2000))
                {
                    var entries = plugin.Entries();
                    if (entries == null || entries.Any(e => e.Id == Game.GameId && e.Installed))
                        continue;
                    InvokeOnUninstalled(new GameUninstalledEventArgs());
                    // The rest of the recomp's games went with it.
                    plugin.Sync(entries, Game.GameId);
                    return;
                }
            });
        }

        public override void Dispose()
        {
            stop.Cancel();
            base.Dispose();
        }
    }
}
