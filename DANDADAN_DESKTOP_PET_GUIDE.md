# Dandadan × #COMPASS Desktop Pet & Blender Guide

All models were extracted directly from `#COMPASS` (`com.nhnpa.cps` v1.291.1) and converted to **VRM 0.x** (for **MateEngine** and **DesktopMate**) plus **full-scale animated Blender 5.2 scenes** (`.blend`).

---

## 1. What's Included

### Ready-to-Use VRM 0.x Avatars (`vrm_output/`)
Every `.vrm` has:
- **Standard VRM 0.x humanoid rig** (0 validation errors, full finger bones where present)
- **VRM Spring Bones + 5 Body Colliders** (Head, Chest, Hips, Left/Right Thighs so hair, ribbons, earrings, and accessories bounce without clipping)
- **12 VRM Facial Expressions** wired to `#COMPASS`'s 16-row anime eye/mouth spritesheet (`Blink`, `Blink_L`, `Blink_R`, `Joy`, `Fun`, `Angry`, `Sorrow`, `A`, `I`, `U`, `E`, `O`)
- **MToon anime shading** with packed textures and translucent/cutout support

| File | Character / Description |
|---|---|
| `Momo_Ayase_00.vrm` | **Momo Ayase** — Default school uniform |
| `Momo_Ayase_01.vrm` | **Momo Ayase** — Alt outfit 1 |
| `Momo_Ayase_02.vrm` | **Momo Ayase** — Alt outfit 2 |
| `Momo_Ayase_AllOutfits.vrm` | **Momo All-in-One Pack** — All 3 outfits + `LeftBigHand` / `RightBigHand` as separate toggleable meshes |
| `Okarun_Normal_00.vrm` / `_01` / `_02` | **Okarun (Normal)** — 3 outfits |
| `Okarun_Turbo_00.vrm` / `_01` / `_02` | **Okarun (Turbo Granny Transformed)** — 3 outfits |
| `Okarun_AllForms.vrm` | **Okarun All-in-One Pack** — All 3 Normal + 3 Transformed forms as separate toggleable meshes |
| `TurboGranny_Bugdoll.vrm` | **Turbo Granny (Maneki-neko) Bugdoll** (`bd00_172`) |
| `Collab_at00_172.vrm` | **Turbo Okarun Collab Costume** (`at00_172`) |
| `Collab_bg00_172.vrm` | **Seiko Ayase Collab Costume** (`bg00_172`) |
| `Collab_cm00_172.vrm` | **Evil Eye Collab Costume** (`cm00_172`) |
| `Collab_gg00_172.vrm` | **Aira / Acro Silky Collab Costume** (`gg00_172`) |

### Full-Scale Animated Blender Scenes (`animated_blends/`)
Each `*_Animated.blend` is imported at **1:1 real-world scale** (~1.6 m) with `Standard` color management, packed textures, full armature, and all **18–24 official `#COMPASS` animations** in Blender's **Action Editor** (idle, reactions, gacha, game start, respawn, etc.).

---

## 2. Option A: MateEngine (Recommended)

**Why MateEngine:** Free, open-source (`shinyflvre/Mate-Engine` on GitHub & Steam), native `.vrm` loading, built-in avatar switching, supports custom animations, and doesn't break on Steam updates.

### Setup
1. Install **MateEngine** from Steam or GitHub Releases (`https://github.com/shinyflvre/Mate-Engine/releases`).
2. Launch MateEngine and open its **Avatar / VRM menu** (right-click the character or system tray icon).
3. Load any `.vrm` from `C:\Users\Beyon\OneDrive\Documents\DDD_CompassGame\vrm_output\`.
4. To switch characters or outfits on the fly, pick another `.vrm` from MateEngine's avatar list (or toggle meshes on `Momo_Ayase_AllOutfits.vrm` / `Okarun_AllForms.vrm`).

### DandadanMatePlugin (Installed via BepInEx 5)
Your `MateEngineX` folder now has **BepInEx 5** + **`DandadanMatePlugin.dll`** installed (`BepInEx/plugins/DandadanMatePlugin.dll`). Restart `MateEngineX.exe` to activate it:

| Hotkey / Control | What It Does |
|---|---|
| **`F8`** | Opens/closes the draggable **Dandadan Mate Controls** panel |
| **`F9`** | Instantly **Hide / Show** the avatar (and tandem partner) without quitting MateEngineX |
| **Disable Cast Shadows** | Turns off cast shadows & shadow planes while keeping **Ultra** anti-aliasing crisp |
| **Auto-Husbando** | Automatically turns `Husbando` ON when loading Okarun (and OFF for Momo) |
| **Live Sit Y-Offset** | Adjusts sitting height **live while she is sitting** on a window/taskbar |
| **Anti-Cheat / Game Guard** | Automatically disables `Window Sitting` whenever anti-cheat or a game process is detected (and restores it when closed); optional *Auto-Hide During Games* toggle |
| **Color Correction** | Real-time Unity Post-Processing **Exposure, Contrast, Saturation, Temperature, Tint, & Light Multiplier** |
| **#COMPASS Anims & Tandem** | Auto-play random `#COMPASS` animations + matching JP voice lines, or click **Trigger Tandem Co-Anim!** to spawn Okarun beside Momo for synced `#COMPASS` co-animations |

*(Config is saved automatically to `MateEngine/BepInEx/config/com.ddd.mateplugin.cfg`, where you can also add extra game process names under `ExtraGameProcesses`.)*

---

## 3. Option B: DesktopMate (Steam + MelonLoader)

### Setup
1. Install **Desktop Mate** on Steam and **.NET 6.0 Desktop Runtime (x64)**.
2. Install **MelonLoader** onto `DesktopMate.exe`.
3. Download **`desktopmate-custom-avatar-loader`** (`YusufOzmen01/desktopmate-custom-avatar-loader`) and extract `Mods/` + `UserLibs/` into your Desktop Mate install folder.
4. *(Optional, for outfit toggling)* Download **`DesktopMate-Clothes-Toggler-Mod`** (`SilverMoonDev/DesktopMate-Clothes-Toggler-Mod`) and drop its DLL into `Mods/`.
5. Launch Desktop Mate (first boot takes a few minutes while MelonLoader generates IL2CPP assemblies).

### Controls & Hotkeys
| Hotkey / Action | What It Does |
|---|---|
| **Click character → `F4`** | Opens the file picker to hot-swap any `.vrm` on the fly |
| **`F1`** *(with Clothes Toggler Mod)* | Opens the mesh/outfit toggle menu — use with **`Momo_Ayase_AllOutfits.vrm`** or **`Okarun_AllForms.vrm`** to toggle outfits, psychic hands, or Normal ↔ Turbo Granny forms without reloading |
| **Drag character** | Pick up and drop onto any open window title bar or taskbar |
| **Right-click / Tray icon** | Desktop Mate settings (scale, transparency, sound, always-on-top) |

---

## 4. Exporting `#COMPASS` Animations to `.vrma` (from Blender 5.2)

If you want to export any of the `#COMPASS` animations from `animated_blends/` as a **VRM Animation (`.vrma`)** file for VRM viewers or MateEngine:
1. Open the character's `*_Animated.blend` in **Blender 5.2**.
2. Switch to the **Dope Sheet → Action Editor** and select the animation you want (e.g., `menu_idle00`, `menu_reaction01`–`06`, `game_start00`).
3. Ensure the VRM Add-on is enabled, then use **File → Export → VRM Animation (.vrma)**.

---

## 5. Folder Map
- `vrm_output/` — All 16 `.vrm` files, their `.blend` source files, and `_preview.png` renders
- `animated_blends/` — Full-scale animated `.blend` scenes with all `#COMPASS` animations
- `dandadan_bundles/` — Original Unity AssetBundles pulled from your phone
- `tools/` — Reusable Python + Blender 5.2 conversion scripts (`extract_compass_mesh.py`, `build_vrm_in_blender.py`, `batch_convert_all.py`, `batch_animated_blends.py`)
