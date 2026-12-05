# PAPERHEAD Sandbox

A sandbox mode for [PAPERHEAD](https://store.steampowered.com/app/2680280/PAPERHEAD/), inspired by ULTRAKILL's sandbox:
an empty arena, a spawner arm, editing tools, a cheats menu and enemy health bars.

![The arena with enemy health bars](docs/arena.jpg)

## Features

- **Empty arena**: a flat 120 m grid arena with its own navmesh, so enemies chase you properly. Start it from the main menu.
- **Spawner arm** (F3): place any enemy, block, object, pickup or level prop where you aim, with a see-through preview of exactly what will appear.
  Switch to *move* mode to drag things around, or *alter* mode to freeze, resize, rotate, copy or delete them.
- **Cheats**: invincibility, infinite ammo, blood, ink and stamina, no weapon cooldown, infinite air jumps, flight, noclip (F4), all weapons and pencil powers.
  One switch turns them all off (and back on, exactly as they were).
- **Enemies**: blind, freeze or make invincible, kill or remove them all, clean up corpses.
- **Health bars** over every enemy, with a fading segment that shows recent damage. Optionally in normal play too.
- **Character and difficulty** can be changed mid-game. Changing character restarts the level and puts back everything you built.
- **World**: game speed from 0.1x to 2x, extra light (up to full bright), third person.
- **Layouts**: save and load up to six builds.
- **Play any level in sandbox mode**, with all of the above.
- **Your saves are safe**: the moment you use the sandbox, saving, achievements and leaderboards switch off until you restart the game.
  If a game update breaks that protection, the sandbox refuses to turn on.

| Spawner arm | Menu |
|---|---|
| ![Spawner arm preview](docs/spawner-arm.jpg) | ![Player tab](docs/menu-player.jpg) |
| ![Spawn tab](docs/menu-spawn.jpg) | ![Game tab](docs/menu-game.jpg) |

## Install

1. Download **`PaperheadSandbox-<version>-with-BepInEx.zip`** from the [latest release](../../releases/latest).
2. In Steam, right-click **PAPERHEAD > Manage > Browse local files**.
3. Extract the zip into that folder (the one with `PAPERHEAD.exe`).
4. **Linux / Steam Deck only**: right-click PAPERHEAD > Properties > Launch options, and paste:
   ```
   WINEDLLOVERRIDES="winhttp=n,b" %command%
   ```
5. Start the game and press **F2**.

Already using BepInEx 5? Take the `plugin-only` zip instead and extract it into the game folder.

### Uninstall

Delete `BepInEx/plugins/PaperheadSandbox`. To remove BepInEx too, also delete `winhttp.dll`, `doorstop_config.ini`,
`.doorstop_version`, `changelog.txt` and the `BepInEx` folder, and clear the launch option.

## Controls

| Key | Action |
|---|---|
| F2 | Sandbox menu |
| F3 | Spawner arm |
| F4 | Noclip |

With the spawner arm out:

| Key | Action |
|---|---|
| 1 / 2 / 3 | Spawn, move or alter mode |
| Click | Place / grab / freeze |
| Mouse wheel | Change item, distance or size |
| R / T | Turn / tilt |
| Right click | Leave frozen (move mode), delete (alter mode) |
| C | Copy what you aim at (alter mode) |
| X | Delete what you aim at |
| Z | Undo the last spawn |
| G | Snap to grid on/off |

Keys can be changed in the menu's **Keys** tab, or in `BepInEx/config/local.paperhead.sandbox.cfg`
along with the interface size, health bar mode and the level the arena is built over.

## Troubleshooting

- **Nothing happens when I press F2**: check that `BepInEx/LogOutput.log` exists after launching. If it doesn't, BepInEx isn't loading:
  on Linux/Steam Deck check the launch option; on Windows make sure `winhttp.dll` is next to `PAPERHEAD.exe`.
- **"The save guard could not be installed"**: a game update changed how saving works. The sandbox stays off to protect your saves until the mod is updated.
- Anything else: open an issue and attach `BepInEx/LogOutput.log`.

## Building from source

You need PAPERHEAD with BepInEx installed, and a .NET SDK (6 or newer).

```
sh build.sh             # builds out/PaperheadSandbox.dll
sh build.sh --install   # ...and copies it into the game's BepInEx/plugins
sh build.sh --package   # ...and makes the release zips in dist/
```

Set `PAPERHEAD_DIR` if the game isn't in the default Linux Steam library, and `DOTNET` if `dotnet` isn't on your PATH.
On Windows, run it from Git Bash or WSL.

## Licence

The mod is MIT licensed (see [LICENSE](LICENSE)). The "with-BepInEx" zip bundles an unmodified BepInEx 5.4.23.6;
see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

This is a fan-made mod, not affiliated with or endorsed by the developers of PAPERHEAD. No game files are included.
