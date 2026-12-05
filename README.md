# RecompLauncher for Playnite

A Playnite library add-on that lists the recomps installed in [RecompLauncher](https://github.com/elripalda/RecompLauncher) and plays them through it. For [RecompLauncher#1023](https://github.com/elripalda/RecompLauncher/issues/1023). Not made by RecompLauncher's developer.

## Install

Needs Playnite 10.45 or newer. Download the `.pext` file from [Releases](https://github.com/vVKamiVv/RecompLauncher-Playnite/releases) and open it, or drag it onto Playnite. Then update your library (Update Game Library → RecompLauncher).

It isn't in Playnite's add-on browser yet: Playnite has paused new add-ons until its new add-on portal opens.

## What it does

- Lists each installed recomp, and each game of a recomp that carries several (`cogbox--gow2`).
- Play runs `recomplauncher.exe --play <id>`, the same command as RecompLauncher's own desktop and Steam shortcuts, so Easy Setup, cloud saves, play time and achievements still work. Playnite times the session: `--play` stays open until the game closes.
- Takes cover, background, icon, logo and description from RecompLauncher's catalog copy (`cache/pc-catalog.json`), and the player's own pictures over them.
- Adds the original game's developer, publisher and release date, and links to the game on recomplauncher.com, its project on GitHub and the original game on IGDB. Each game of a recomp that carries several gets its own.
- Saves each game's logo where themes look for it (`ExtraMetadata\games\<id>\Logo.png`), without replacing one that's already there.
- Download Metadata → Official Store fills a game's details again from the catalog.
- RecompLauncher is in Playnite's 3rd Party Clients menu.
- Brings over RecompLauncher's play time and last played the first time a game is added.
- A recomp uninstalled in RecompLauncher shows as not installed in Playnite at the next library update.
- Install and Uninstall in Playnite open the game's page in RecompLauncher, where you press Install or Uninstall. Playnite follows once RecompLauncher has done it. Close RecompLauncher without installing and Playnite stops waiting. Playnite can't call off an uninstall, so it waits until you uninstall or close Playnite.
- A portable RecompLauncher: pick its `recomplauncher.exe` in the add-on's settings (Add-ons → Extension settings → Libraries → RecompLauncher). Its games and data come from the `data` folder beside it.
- Optional, in the same settings: add the games saved in RecompLauncher (Add to Library) as not installed, and name games after the original game ("The Legend of Zelda: Majora's Mask" rather than "2 Ship 2 Harkinian"). Names change for games added from then on; Download Metadata renames the others.

Thanks to [umbertomarotta](https://github.com/umbertomarotta), whose own RecompLauncher add-on gave the ideas for the game details and links, logos, Download Metadata, the 3rd Party Clients entry, saved games and original names. No code was copied: these were written fresh here.

It only reads RecompLauncher's files (`library.json` and the catalog copy) and never writes them. Windows only, like Playnite.

## Build

Needs the .NET SDK (8 or newer).

```
dotnet build src -c Release
dotnet test tests
```

Pack it with Playnite's Toolbox, which comes with Playnite:

```
Toolbox.exe pack src/bin/Release <output folder>
```

A release uploads that `.pext` and adds its version to `installer.yaml`, the file Playnite's add-on browser reads for updates.

Debug builds read `RL_TEST_DATA` (a stand-in data folder) and `RL_TEST_EXE` (a stand-in launcher), so trying it never touches a real library or starts the real launcher.
