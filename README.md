# RecompLauncher for Playnite

A Playnite library add-on that lists the recomps installed in [RecompLauncher](https://github.com/elripalda/RecompLauncher) and plays them through it. For [RecompLauncher#1023](https://github.com/elripalda/RecompLauncher/issues/1023).

## What it does

- Lists each installed recomp, and each game of a recomp that carries several (`cogbox--gow2`).
- Play runs `recomplauncher.exe --play <id>`, the same command as RecompLauncher's own desktop and Steam shortcuts, so Easy Setup, cloud saves, play time and achievements still work. Playnite times the session: `--play` stays open until the game closes.
- Takes cover, background, icon and description from RecompLauncher's catalog copy (`cache/pc-catalog.json`), and the player's own pictures over them.
- Brings over RecompLauncher's play time and last played the first time a game is added.
- A recomp uninstalled in RecompLauncher shows as not installed in Playnite at the next library update.

It only reads RecompLauncher's files (`library.json` and the catalog copy) and never writes them.

## Not done yet

- Install and Uninstall from Playnite (open the game in RecompLauncher instead).
- A portable RecompLauncher that isn't in Windows' installed programs isn't found.
- Windows only, like Playnite.

## Build

Needs the .NET SDK (8 or newer).

```
dotnet build src -c Release
dotnet test tests
```

Copy `src/bin/Release/` (`RecompLauncherLibrary.dll`, `extension.yaml`, `icon.png`) to `Playnite/Extensions/RecompLauncher_Library/`, or pack it with Playnite's Toolbox (`Toolbox.exe pack`).

Debug builds read `RL_TEST_DATA` (a stand-in data folder) and `RL_TEST_EXE` (a stand-in launcher), so trying it never touches a real library or starts the real launcher.
