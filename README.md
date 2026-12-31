# Dandadan Desktop Companion (`mate-engine-ddd`)

A custom **UnityDoorstop** plugin for **[MateEngineX](https://github.com/shinyflvre/Mate-Engine)** built around **Momo Ayase**, **Okarun**, and **Turbo Granny** (and compatible with any VRM 0.x avatar).

It cleans up MateEngineX startup and taskbar sitting, adds foot-to-taskbar IK, a hover ghost outline with click passthrough, Momo's psychic giant hands, rebindable global hotkeys, and `#COMPASS` animation + voiced speech-bubble support.

---

## Trailer & Screenshots

https://github.com/user-attachments/assets/dcb2efa2-c786-41fe-94d6-f56ce9447b40

| Taskbar Sitting (Outfit 1) | Voiced `#COMPASS` Anims & Speech Bubbles |
| :---: | :---: |
| ![Taskbar Sitting](docs/media/01_taskbar_sitting.png) | ![COMPASS Anims and Speech Bubbles](docs/media/03_compass_anim_speech.png) |

| Psychic Giant Hands | Tandem Co-Op (Momo + Okarun) |
| :---: | :---: |
| ![Psychic Giant Hands](docs/media/04_psychic_hands.png) | ![Tandem Co-Op](docs/media/05_tandem_coop.png) |

| Outfits & Characters | Hover Ghost Silhouette |
| :---: | :---: |
| ![Characters and Outfits](docs/media/06_characters_outfits.png) | ![Hover Ghost Silhouette](docs/media/02_hover_ghost.png) |

| Rebindable Global Hotkeys | Clickable Outfit Thumbnails |
| :---: | :---: |
| ![Rebindable Hotkeys](docs/media/07_controls_hotkeys.png) | ![Models Tab Thumbnails](docs/media/08_models_thumbnails.png) |

> **Note on assets:** The git repository contains only the open-source plugin code, English subtitle transcripts, and conversion scripts. The plugin works out of the box with any VRM 0.x avatar in MateEngineX. If you download the plug-and-play `DandadanMateMod_v1.0.0.zip` from **Releases**, all models, animations, and voice assets are pre-arranged in `Mods\DandadanAssets\` and auto-detected with zero config.

---

## What It Adds

### Window, Startup & Taskbar
- **No Boot Flash:** Keeps MateEngineX's startup window off-screen until transparency is active and the avatar is scaled and positioned.
- **Taskbar & Window Sitting:** Remembers your monitor, scale, and sit/stand state across restarts, with 3D taskbar depth clipping and a brief glow flash when entering or leaving sit mode.
- **Window Maximize Fall:** If the window your avatar is sitting on maximizes, they fall onto the taskbar and get back up.
- **Multi-Monitor & Fullscreen Auto-Hide:** One hotkey to jump between monitors (`Ctrl+Alt+N`), plus automatic hiding during fullscreen games/videos.
- **Game / Anti-Cheat Guard:** Automatically pauses window-sitting (and can optionally hide the avatar) while games are running.

### Poses, IK & Interactions
- **Planted-Foot Leg IK:** Keeps standing feet planted flat on top of the taskbar without sliding or clipping into each other, with smooth transitions between animations.
- **Custom Character Poses & Breathing:** 4 masculine sitting poses + standing crossed-arms idle for Okarun, skirt draping for Momo's maid dress, and custom standing, sitting (crossed-legs lean-back, lounging/laying down, 3/4 upright sit with 3D taskbar masking), and pick-up grab animations (scruff dangle & furious fight punches) for Turbo Granny.
- **Hover Ghost & Click Passthrough:** White outline silhouette on hover so you can still see what's behind your avatar; middle-click the avatar anytime to toggle click passthrough.
- **Psychic Giant Hands:** Custom seafoam glass shader for Momo's psychic hands with multiple animated poses (`Auto Cycle`, `Guard Arch`, `Psychic Grab`, `Palm Blast`, `Victory Spread`).
- **UI & Hover Tweaks:** Clamps MateEngine's right-click radial wheel inside the desktop without cursor tilting, plus toggles to disable MateEngine's default groin-cover hover reaction and cursor head/torso tracking.

### Visuals, Audio & Controls
- **Lighting, Outline & AO:** Disable cast/floor shadows while keeping Ultra AA, optional anime black outline, exposure/contrast/saturation/rim light controls, and baked crease AO.
- **Character & Accessory Toggles:** Quick-swap between all 10 outfits/characters via clickable thumbnail cards in the **Models** tab, plus live **Turbo Okarun Mask** (`Full` / `Half` / `Off`) and **Turbo Granny Backpack** toggles.
- **`#COMPASS` Animations & Tandem Co-Op:** 54 animations and poses across Momo, Okarun, and Turbo Granny — play, loop, or auto-cycle `#COMPASS` `.cmusc` animations with matched Japanese voice lines, lip-sync mouth visemes, English speech bubbles, and synced Momo + Okarun co-op animations.
- **In-App Controls (`Ctrl+Alt+M`) & Rebindable Hotkeys:** 5-tab overlay (**Visuals**, **Models**, **Audio**, **Anims**, **Hotkeys**) plus right-click system tray shortcuts. Every global hotkey can be rebound, cleared, or disabled.

---

## Requirements

- **Windows 10 / 11** (64-bit)
- **[MateEngineX](https://github.com/shinyflvre/Mate-Engine/releases)**
- **[UnityDoorstop 4.x](https://github.com/NeighTools/UnityDoorstop/releases)** (x64 `winhttp.dll` + `doorstop_config.ini`)
- **[.NET SDK](https://dotnet.microsoft.com/download)** *(only needed if building from source)*

---

## Installation

> **Note:** No MateEngineX binaries or game files are bundled in this repo. Install MateEngineX from its official source first.

### 1. Install MateEngineX / MateEngine Legacy
1. Download and extract the free GitHub build (**MateEngineX / MateEngine Legacy 4.0**) from [shinyflvre/Mate-Engine Releases](https://github.com/shinyflvre/Mate-Engine/releases). *(Note: this plugin is built for the free GitHub release, not the rewritten Steam "MateEngine 2".)*
2. Open your MateEngine install folder (where `MateEngineX.exe` / `MateEngine.exe` lives).

### 2. Install UnityDoorstop
1. Download **`doorstop_win_release_*.zip`** from [NeighTools/UnityDoorstop Releases](https://github.com/NeighTools/UnityDoorstop/releases).
2. Open the **`x64`** folder inside the zip and copy **`winhttp.dll`** into your `MateEngine` folder next to `MateEngineX.exe`.
3. *(If you're extracting `DandadanMateMod_v1.0.0.zip` in Step 3, it already includes a pre-configured `doorstop_config.ini` — you don't need to copy or edit Doorstop's own `.ini`. If building from source instead, copy `doorstop_config.ini` from `x64` and set `target_assembly=Mods\DandadanMatePlugin.dll`:)*

```ini
[General]
enabled=true
target_assembly=Mods\DandadanMatePlugin.dll
redirect_output_log=false
ignore_disable_switch=false

[UnityMono]
dll_search_path_override=
debug_enabled=false
```

### 3. Add the Plugin (`DandadanMateMod_v1.0.0.zip`)
- **From Releases (easiest — zero-config plug-and-play):** Download `DandadanMateMod_v1.0.0.zip` from the Releases page and extract it directly into your `MateEngine` folder (next to `MateEngineX.exe`). This places `Mods\DandadanMatePlugin.dll`, `Mods\DandadanAssets\`, and a pre-configured `doorstop_config.ini` in the right spots automatically.
- **Or build from source:**
  ```powershell
  git clone https://github.com/BeyondSmash/mate-engine-ddd.git
  cd mate-engine-ddd
  dotnet build .\DandadanMatePlugin\DandadanMatePlugin.csproj -c Release -p:MateDir="C:\Path\To\MateEngine"
  ```
  The build copies `DandadanMatePlugin.dll` straight into `<MateDir>\Mods\DandadanMatePlugin.dll`.

### 4. Launch MateEngineX & Pick Your Character
1. Run `MateEngineX.exe` normally and press **`Ctrl+Alt+M`** (or right-click the MateEngine tray icon -> **Dandadan Controls**) to open the menu.
2. Go to the **Models** tab and click whichever Dandadan character/outfit you want as your desktop companion.

### Uninstall / Disable
- **Temporarily disable:** Set `enabled=false` in `<MateEngine>\doorstop_config.ini` and restart MateEngineX.
- **Remove completely:** Close MateEngineX and delete `<MateEngine>\Mods\DandadanMatePlugin.dll`, `winhttp.dll`, and `doorstop_config.ini` (and optionally `%USERPROFILE%\AppData\LocalLow\Shinymoon\MateEngineX\DandadanMatePlugin.ini`).

---

## Default Controls & Hotkeys

All global hotkeys can be rebound, cleared, or turned off (Tray-only mode) in the **Hotkeys** tab.

| Default Shortcut | Action |
|---|---|
| `Ctrl + Alt + M` | Toggle **DANDADAN Mate Controls** panel |
| `Ctrl + Alt + V` | Hide / Show Avatar |
| `Ctrl + Alt + F` | Freeze / Unfreeze current animation frame |
| `Ctrl + Alt + A` | Cycle next animation |
| `Ctrl + Alt + N` | Move avatar to next monitor |
| `Ctrl + Alt + R` | Restart MateEngineX |
| **Middle-click avatar** | Toggle Click Passthrough |
| **Scroll on avatar** | Scale avatar size |
| **Drag avatar** | Move or drop onto taskbar / window title bar to sit |
| **Right-click tray icon** | Quick access to plugin & MateEngine toggles |

---

## Optional: `#COMPASS` Models, Animations & Voice Assets

If you have extracted `#COMPASS` assets (see [`tools/`](tools/) and [`DANDADAN_DESKTOP_PET_GUIDE.md`](DANDADAN_DESKTOP_PET_GUIDE.md)), lay them out like this and point `CompassRoot` to that folder:

```text
<CompassRoot>/
├── compass_anims/        # .cmusc animation clips
├── dandadan_audio/       # .wav voice lines + voice_transcripts.csv
└── vrm_output/
    ├── *.vrm             # VRM 0.x character models
    ├── *_preview.png     # Optional outfit thumbnails for the Models tab
    └── ao_maps/          # Optional *_ao.png baked crease AO maps
```

English voice transcripts (`dandadan_audio/voice_transcripts.csv`) are included in the repo for speech-bubble subtitles.

---

## Config & Logs

| File | Path |
|---|---|
| **Plugin Config (INI)** | `%USERPROFILE%\AppData\LocalLow\Shinymoon\MateEngineX\DandadanMatePlugin.ini` |
| **Plugin Log** | `<MateEngine>\Mods\DandadanMatePlugin.log` |
| **Unity Player Log** | `%USERPROFILE%\AppData\LocalLow\Shinymoon\MateEngineX\Player.log` |

All settings and custom hotkeys save automatically to `DandadanMatePlugin.ini`. Delete it while MateEngineX is closed to reset to defaults.

---

## Troubleshooting & FAQ

- **Menu doesn't open with `Ctrl+Alt+M`:**
  - Check if `<MateEngine>\Mods\DandadanMatePlugin.log` was created when MateEngineX launched.
  - If there's no log file, double-check that `winhttp.dll` (x64 UnityDoorstop 4) and `doorstop_config.ini` are next to `MateEngineX.exe` and `target_assembly=Mods\DandadanMatePlugin.dll` is set.
  - You can always open the panel from **Right-click MateEngine tray icon -> Dandadan Controls**.
- **Part or half of my screen turned solid black after a GPU driver crash / timeout (TDR):**
  - If Windows resets your graphics driver (e.g., an AMD/NVIDIA TDR timeout), MateEngineX's always-on-top transparent overlay can lose its DWM/DirectX alpha transparency and turn into a solid black rectangle covering part of the screen.
  - The plugin automatically attempts to re-apply DWM transparency after a DWM/driver reset, but if Unity's DirectX swapchain itself was lost, press **`Ctrl+Alt+R`** (Restart MateEngine) or close/restart `MateEngineX.exe` from the system tray or Task Manager — that clears the black rectangle immediately.
- **Antivirus flags `winhttp.dll`:** Common false positive on UnityDoorstop proxy DLLs. Grab it directly from the official [UnityDoorstop releases](https://github.com/NeighTools/UnityDoorstop/releases).
- **Resetting a bad hotkey:** Open the panel from the tray icon, go to **Hotkeys**, and hit **Reset All Hotkeys to Defaults**.
- **Privacy & Anti-Cheat:** Everything runs 100% locally inside `MateEngineX.exe` with no network calls or telemetry. Window-sitting pauses automatically while games are running.
- **Platform:** Windows 10/11 64-bit only (uses Win32 APIs). Tested on MateEngineX (Unity Mono) with UnityDoorstop 4.x x64.

---

## Repo Layout

```text
.
├── DandadanMatePlugin/          # C# (.NET Framework 4.7.2) UnityDoorstop plugin
│   ├── Entrypoint.cs            # Doorstop entrypoint & boot window guard
│   ├── DandadanMatePlugin.cs    # Core controller, IK, sitting, visuals, audio, hotkeys & UI
│   ├── CompassPosePlayer.cs     # #COMPASS .cmusc animation parser & pose player
│   ├── PsychicHand.cs           # Seafoam glass shader & animated psychic hands
│   └── DandadanMatePlugin.csproj
├── dandadan_audio/
│   └── voice_transcripts.csv    # English subtitles for speech bubbles
├── docs/media/                  # Screenshots & showcase trailer
├── tools/                       # Python & Blender conversion/extraction scripts
├── LICENSE
└── README.md
```

---

## License & Credits

- Original plugin source code in this repository is licensed under the **[MIT License](LICENSE)** for free, non-commercial use.
- **[MateEngine / MateEngineX](https://github.com/shinyflvre/Mate-Engine)** by Shinymoon / shinyflvre
- **[UnityDoorstop](https://github.com/NeighTools/UnityDoorstop)** by NeighTools
- Unofficial fan-made plugin, not affiliated with or endorsed by MateEngine/Shinymoon, Yukinobu Tatsu / Shueisha (*Dandadan*), or NHN PlayArt / Dwango (*#COMPASS*).
