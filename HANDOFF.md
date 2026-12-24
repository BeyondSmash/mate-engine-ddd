# DDD_CompassGame / DandadanMatePlugin — Handoff

**Updated:** 2026-12-23 20:52 EST  
**Repo:** `C:\Users\Beyon\OneDrive\Documents\DDD_CompassGame` (`https://github.com/BeyondSmash/mate-engine-ddd`, branch `main`, HEAD `1dd1238`)  
**Target App:** `C:\Users\Beyon\OneDrive\Desktop\MateEngine\MateEngineX.exe`  
**CRITICAL Deploy Path:** `C:\Users\Beyon\OneDrive\Desktop\MateEngine\Mods\DandadanMatePlugin.dll` (loaded by `doorstop_config.ini` — **NOT** the root `MateEngine\` folder!)  
**Plugin Log:** `C:\Users\Beyon\OneDrive\Desktop\MateEngine\Mods\DandadanMatePlugin.log`  
**Plugin Config (INI):** `C:\Users\Beyon\AppData\LocalLow\Shinymoon\MateEngineX\DandadanMatePlugin.ini`  

---

## Hard Rules & User Preferences

1. **Opus Model Rule:** Whenever the user asks for Opus, **ALWAYS** use **`claude-opus-5-6`** (or a newer/better Opus). **NEVER** use Opus 4.6 or any older Opus.
2. **Shell:** Windows PowerShell 5.1 (no `&&`/`||` chaining; use `;`).
3. **Detached Launch:** Always relaunch MateEngineX detached via `Invoke-CimMethod -ClassName Win32_Process -MethodName Create` and verify with `Get-Process -Name MateEngineX`.
4. **Never overwrite user's `SavedAnchorBottom` / `SavedScale` / `SavedWinX/Y` in INI manually** unless asked.
5. **Stripped Unity 6.2 APIs in MateEngineX (DO NOT USE):**
   - `Screen.SetResolution`, `Mathf.PI`, `Mathf.Rad2Deg`, `Vector3.SignedAngle`, `Transform.localEulerAngles` getter, `UnityEngine.Rendering.BlendMode`, `Collider`, `Light.shadows` setter, `Camera.allowMSAA`, `QualitySettings.antiAliasing`, `Renderer.materials` (use `sharedMaterials`), `Process.GetProcesses()`, `AudioSource.time`, direct `ImageConversion` reference (use `Type.GetType("UnityEngine.ImageConversion, UnityEngine.ImageConversionModule")`).
6. **Multi-Monitor + DPI Context:** User is on laptop (`1920x1200` primary at **125% Windows DPI scaling** = `1536x960` logical, plus `1920x1080` secondary).
7. **Verify Visually / Don't Guess:** Always inspect `DandadanMatePlugin.log`, `GetWindowRect`, and (when needed) screenshots before claiming a positioning/visual bug is fixed.

---

## Top Priority Open Issues (Fix First!)

### 1. Startup / Restart Window Positioning & Floating / Below-Taskbar Bug (HIGHEST PRIORITY)
- **Symptoms:**
  - On restart, the avatar initially appears **below the taskbar** (only her speech bubble peeks above the taskbar), and then 1–2 seconds later jumps to **floating way above the taskbar** (especially on `BETA_PET_WINDOW_LAY` and sitting poses).
  - Root cause visible in log `[20:49:13]..[20:49:18]`:
    - Too many competing Y-position systems fighting each other:
      1. MateEngineX's own `SaveLoadHandler` + `AvatarWindowHandler` + `AvatarTaskbarController`
      2. `ApplySavedSessionOnce("pass1")` & `("pass2")`
      3. `UpdateCameraHeadroom()` (`MoveWindow` expansion)
      4. `StartupFloorClamp("preReveal")` (runs before `BETA_PET_WINDOW_LAY` finishes settling)
      5. `liveFloorGuard` in `LateUpdate()`
      6. `shouldSnap` (`Snap Standing to Taskbar Top`)
  - **What needs to happen:** Consolidate into **one clean, deterministic startup & positioning architecture**:
    - Understand exact MateEngineX window/avatar coordinates for standing vs sitting vs `BETA_PET_WINDOW_LAY` (inspect `AvatarTaskbarController` & `AvatarWindowHandler` IL in `Assembly-CSharp.dll`).
    - Eliminate competing `MoveWindow` calls; ensure the avatar sits/stands cleanly on the taskbar immediately on reveal with **zero** post-reveal jump, **zero** below-taskbar spawn, and **zero** floating.

### 2. MateEngineX Loading / Boot Window Flashes Fullscreen Instead of Hidden/Background
- **Symptom:** On restart, the opaque Unity startup window appears huge/fullscreen (`1930x1247`) over the user's apps for ~2–3 seconds before transparency kicks in.
- **Root Cause:**
  1. Earlier `MoveWindow` expansion caused Unity to save `Screenmanager Resolution Width/Height` (`1930x1247`) into `HKCU\Software\Shinymoon\MateEngineX`.
  2. Our `SetWindowPos(HWND_BOTTOM)` in `Update()` only runs *after* `Canvas.willRenderCanvases` (~2s into boot), too late to prevent the initial splash window from flashing on top.
- **What needs to happen:**
  - Keep the Unity window genuinely hidden/background from the very first millisecond of boot (e.g., reset Unity's saved boot resolution or hide/send-to-bottom in `Doorstop.Entrypoint.Start()` via a tiny native polling thread until `UnityWndClass` is created and `startupRevealed == true`), and only show/topmost it once `UniWindowController.isTransparent == true` AND the avatar is fully posed, scaled, and positioned.

### 3. Verify & Stabilize Recent Fixes
- **Scale stability on restart & hover:** Verify `SaveLoadHandler.Instance.data.avatarSize` sync + `EnforceAvatarScaleLimits()` + hover-entry sync prevent any scale jump 1–2s after restart or on hover.
- **3D Taskbar Depth Slice:** User reported Z-depth was flawed during sitting; verify `GetCurrentMonitorTaskbarPixels()` + `taskbarDepthQuad` aligns cleanly with the taskbar top edge during `PET_SIT_*` poses.
- **Mouth Expressions / Dialogue Visemes:** Moved `UpdateVoiceExpressions()` to `LateUpdate()` after `VRMBlendShapeProxy` (`d476ec1`); verify mouth visibly animates during Japanese voice lines and manual 16×16 picker.
- **Standing Feet / Rigid Floor:** Verify `ApplyAutoFootFloorIK` (rigid `Hips` floor clamp + flat-sole ankle leveling + `otherFoot` anti-pigeon-toe yaw clamp) looks natural across `#COMPASS` animations without twitching or pigeon-toeing.

---

## Working Features (Do Not Break)

- **Plugin Source:**
  - `DandadanMatePlugin/DandadanMatePlugin.cs` (main plugin + IMGUI `Ctrl+Alt+M` menu)
  - `DandadanMatePlugin/PsychicHand.cs` (Opus 5.6 radial-Fresnel seafoam glass shader for Momo's giant psychic hands; sliders: `Hand Size`, `Hand Fill`, `Hand Glow`, `Hand Rim`)
- **Build Command:**
  ```powershell
  dotnet build 'C:\Users\Beyon\OneDrive\Documents\DDD_CompassGame\DandadanMatePlugin\DandadanMatePlugin.csproj' -c Release
  ```
- **Momo Outfit 2 (`vrm_output/Momo_Ayase_01.vrm`):** Seamless jacket weights + 4-sphere thigh colliders + real-time 3-joint `UpdateCoatLapDrape` (`Coat Lap Lift` slider) + detached rear coat chains.
- **Baked Crease AO (`vrm_output/ao_maps/*_ao.png`):** Seamless 1024×1024 Cycles AO composited at runtime (`Enable Baked Crease AO` + `AO Strength`).
- **Hover Ghost Silhouette & Click Passthrough:**
  - Crisp GPU-skinned `VRM/MToon` twin white outline (`Ghost Stroke` slider), `BlinkOverlay` hidden during hover.
  - Coordinated with `Kirurobo.UniWindowController.opacityThreshold` (`-1f` over ghost fill when passthrough OFF so 0% fill is 100% scrollable/draggable; `2f` when passthrough ON; `0.1f` off-avatar). **NEVER** set `isHitTestEnabled = false` (causes `UpdateClickThrough()` `else` branch to force `isClickThrough = true`).
  - Middle-mouse button on avatar toggles Click Passthrough with floating toast.
- **Passive Blink Fix (`7d38a12` by Opus 5.6):** Threshold `0.83f`, max hold `0.095s`.
- **`"Hips"` Alias Child:** Under `Character1_Hips` so MateEngineX's `RuntimeModelStats.HasProperArmature()` passes.
- **Lock Head / L-Foot / R-Foot, Head Yaw/Roll, Arm Spread, Disable Cursor Head/Torso Tracking, Auto-Play `Pool` (paused while sitting), Speech Bubble with pointer tail.**

---

## Recent Commits (`main`)

- `1dd1238` Keep boot window in background until transparent reveal, scale-aware speech bubble head anchor, and sync scale on hover entry
- `52af8d0` Pause Pool auto-play while sitting, restore exact taskbar pixel height for 3D Depth Slice, and eliminate sitting jitter
- `3f0bf60` Break Snap-to-Taskbar feedback loop (clamp overlap to actual taskbar height + per-frame overlay top guardrail)
- `d476ec1` Fix mouth visemes in LateUpdate after VRMBlendShapeProxy, sync SaveLoadHandler.data.avatarSize on restore, and cap overlay window Y so Snap never pushes menu off-screen
- `c78b8f8` Fix Pool mode stuck on held loop + rigid floor Hips clamp + geometry-exact anti-pigeon-toe foot yaw
- `0debe67` Clamp Mate Controls menu height and bottom strictly inside monitor work area above taskbar
- `44b93ee` Fix top/bottom window clipping guardrail, twitch-free foot IK + anti-pigeon-toe yaw clamp, Foot Pitch on #COMPASS anims, and scale sync
- `7d38a12` (Opus 5.6) Momo psychic hands Fresnel glass shader + passive blink fix
