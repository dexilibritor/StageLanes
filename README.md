# StageLanes

**Custom highway themes for STAGE TOUR** on Steam (Windows). Four polished highways are built in, and any picture you drop into a folder becomes one too.

![Midnight Slate during a song](docs/midnight-slate-stage.jpg)

StageLanes changes only how the highway looks. Timing, input, scoring and notes are untouched, and so is the stage behind it. This is an unofficial mod, not affiliated with or endorsed by RedOctane Games. This repository contains no game files. Screenshots show STAGE TOUR, which belongs to its owners.

## Add your own highway
1. Put a PNG or JPG in the `Custom Highways` folder, inside your STAGE TOUR folder.
2. In a song, press **F6** until it appears.

> **No `Custom Highways` folder?** It is not in the ZIP. The mod creates it the first time you start the game with StageLanes installed. You can also make it yourself, with exactly that name, next to the `BepInEx` folder.

The file name becomes the highway's name. Pictures can be added while the game is running. The mod darkens each one so notes stay readable, matches the edge lights to its colors, turns sideways phone photos upright and hides the seam where it repeats. Tall pictures work best, for example 1080 x 1920.

![A picture of butterflies and flowers used as a highway](docs/custom-picture.jpg)

*One picture dropped into the folder. The mod did the rest.*

## Built-in highways
| Name | Look |
|---|---|
| Midnight Slate | Polished obsidian with water droplets and cool edge lights |
| Sunset Drive Soft | Dark plum glass with edges drifting between orange and pink |
| Cinematic | Black anodized metal, warm on one side and teal on the other |
| Night Drive Soft | Midnight blue anodized metal with streaming amber lights |
| Original | The game's own highway |

| | |
|---|---|
| ![Midnight Slate](docs/midnight-slate.jpg) **Midnight Slate** | ![Sunset Drive Soft](docs/sunset-drive-soft.jpg) **Sunset Drive Soft** |
| ![Cinematic](docs/cinematic.jpg) **Cinematic** | ![Night Drive Soft](docs/night-drive-soft.jpg) **Night Drive Soft** |

*All screenshots were taken in the game, together with [Stage Tour Visuals](https://github.com/dexilibritor/StageTourVisuals), which adds the note colors, buttons and flames.*

## Requirements
- BepInEx 6 IL2CPP (developed against build 793)
- Works with or without [Stage Tour Visuals](https://github.com/dexilibritor/StageTourVisuals)
- Developed and tested on five-fret guitar
- Offline use is recommended. The game has a file-integrity check whose scope is unknown, and this mod does not touch it.

## Install
1. Install [BepInEx 6 IL2CPP](https://builds.bepinex.dev/projects/bepinex_be) and run the game once, then close it.
2. Download `StageLanes-0.7.0.zip` from the [latest release](https://github.com/dexilibritor/StageLanes/releases/latest).
3. Extract it into your STAGE TOUR folder, the one that already contains a `BepInEx` folder.
4. Start the game through Steam and press **F6** in a song. The first launch also creates the `Custom Highways` folder, which is not in the ZIP.

To update, extract the new version over the old one. To use your own build, replace `HighwayThemeEngine.dll` in `BepInEx\plugins\StageTourHighwayThemes`.

**Uninstall:** delete that plugin folder, `Custom Highways`, `BepInEx\config\HighwayThemes` and `BepInEx\config\local.stagetour.highwaythemes.cfg`.

## Keys during a song
| Key | What it does |
|---|---|
| F6 / F4 | Next / previous highway. Your choice is remembered. |
| F7 | Soft sheen toward the far end, on or off |
| F5 | Read settings and theme files again |

All keys can be changed in the settings.

## Settings
Edit `BepInEx\config\local.stagetour.highwaythemes.cfg`, created on the first launch. Save during a song and the highway updates within about a second.

| Setting | What it does |
|---|---|
| `Theme` | The highway in use |
| `Favorites` | Built-in highways the keys switch between. Blank = all. Your pictures are always included. |
| `PictureBrightness` | Brightness of your own pictures |
| `ReflectionIntensity` | Overall shine. 0 = matte |
| `ViewSheen` | Sheen that grows toward the far end. 0 = off |
| `HitLineGlow` | Glow of the buttons in the surface |
| `TopFade` | Softness of the far end. 0 = the game's own |
| `SmoothShading` | Finer dark shades, so soft light has no visible steps |
| `ReduceMotion` | Turns off all movement |

For full control over colors, lines and lights, write a theme file. [How to make a theme](assets/HOW%20TO%20MAKE%20A%20THEME.txt) explains it.

## Build
Install the .NET SDK (6 or newer) and run the game once with BepInEx, so the `interop` folder exists. Then, in this folder:

```
dotnet build StageLanes.csproj -c Release -p:GameDir="C:\Program Files (x86)\Steam\steamapps\common\STAGE TOUR"
```

The result is `bin\Release\net6.0\HighwayThemeEngine.dll`. The tests need no game files, only the .NET 8 SDK:

```
dotnet run --project tests
```

## Where things are
| File | Purpose |
|---|---|
| `src/Plugin.cs` | Entry point, version number, settings, keys and live reload |
| `src/Themes.cs` | Theme files, the list of theme settings and the picture folder |
| `src/Picture.cs` | Turns any picture into a board: brightness, colors, seam |
| `src/Rig.cs` | Applies a theme to a highway and undoes it afterwards |
| `src/Polish.cs` | Reflections, smooth shading and the top fade |
| `src/Art.cs` | Paints the board image and small light textures |
| `assets/` | Built-in themes, surfaces and guides |
| `tools/make_textures.py` | Draws the built-in surfaces |

The mod was first called Highway Theme Engine. Its files, plugin folder and settings keep that name, so updates do not lose anyone's settings.

For a new version, update the number in `src/Plugin.cs` and add an entry to `CHANGELOG.md`.

## Known limits
- The longer top fade is used only when one highway is on screen.
- Custom pictures are new in 0.7.0. If one looks wrong, please open an issue and attach the picture.

## Credits
On-screen names use letters from [Open Sans](https://github.com/googlefonts/opensans), under the license in `assets`.
