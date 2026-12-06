# Road Rash (1996) — Windows 10/11 UX Enhancement Suite

A zero-redesign User Experience enhancement suite and standalone executable installer for the original 1996 Windows 95 PC release of **Road Rash**.

Keeps the original `ROADRASH.EXE`, artwork, menus, audio, and gameplay 100% authentic while fixing every major modern Windows 10/11 annoyance.

> **Legal Notice:** This project contains **zero copyrighted Electronic Arts game files**. You must own and supply your own original Road Rash (1996 PC) installation.

![Road Rash (1996) UX Enhancement Installer](docs/installer-preview.png)

---

## Features

- **Modern Display, Scaling & Stability (`cnc-ddraw v7.1.0.0`)**
  - Permanently fixes Windows 10/11 256-color rainbow palette corruption.
  - True **Borderless Fullscreen** (zero display mode-switch flicker) + `Alt+Enter` toggle for resizable Windowed mode.
  - Preserves **4:3 original aspect ratio** with crisp upscaling shaders (Catmull-Rom, Nearest Neighbor, Lanczos, CRT Scanlines, Bilinear).
  - Smooth **60 FPS pacing + VSync** for 120/144/240 Hz monitors, **Single-Core CPU affinity** to prevent multi-core freezes, proper menu mouse alignment, and Cinepak AVI cutscene compatibility.
- **MIDI Volume Bug Fix & Rich SoundFont Music (`TinySoundFont` + `GeneralUser GS v1.471`)**
  - Fixes the Windows Vista–11 bug where Road Rash’s `midiOutSetVolume` calls alter SFX, engine, and menu soundtrack volume.
  - Built-in software SoundFont synthesizer plays `GRUNGE1–5.MID` with rich rock guitars and drums out of the box—no external MIDI drivers needed. Drop any custom `.sf2` into `AUDIO\SOUNDFONTS\` to switch soundfonts.
- **Plug-and-Play XInput Controller Support + Authentic Controls**
  - Hot-pluggable Xbox / PlayStation (via XInput) controller support works **simultaneously** with keyboard controls.
  - Preserves the authentic **Classic 1996 keyboard layout** (`Arrows`, `Enter` = Kick, `Space` = Punch/Backhand, `Insert`/`Num 0` = Swing, `N` = Nitro, `Home`/`PgUp` = Lean, `D` = Dismount), with optional Modern Arrows and WASD presets in the launcher.
- **Instant Clean `Alt+F4`, Window Close & `Alt+Tab`**
  - Fixes Road Rash’s original window hooks that swallowed `Alt+F4` / `WM_CLOSE` and blocked `Alt+Tab`.
  - Cleanly shuts down audio and backs up saves before exiting.
- **Portable Mode, Optimal Defaults, Language Switcher & Save Backups**
  - Redirects `HKLM\SOFTWARE\Electronic Arts\RoadRash 95` → `HKCU` (no Admin required) and dynamically resolves the game's current folder as `Path`.
  - Enables `640×480` Hi-Res races, High-Res Bikers, High-Res Cars, and disables Win95 Dial-Up warnings.
  - Unlocks all 5 bundled game languages (`ENU`, `DEU`, `ESP`, `FRA`, `ITA`) via a 1-click dropdown.
  - Redirects Save/Load dialogs to `SAVES\` with automatic 3-slot rolling backups (`SAVES\_backups\`).
- **Modern LAN Multiplayer (`IPXWrapper v0.8.0`)**
  - Restores Mano-a-Mano LAN play over modern UDP without legacy IPX drivers.
- **Safe, Reversible Installer & 1-Click Uninstaller**
  - Auto-detects existing Road Rash folders (or prompts you to browse manually).
  - Automatically backs up `AWEMAN32.DLL` (and original `ROADRASH.EXE` if the optional v1.0A signature-verified No-CD patch is enabled).
  - Includes a **1-click Uninstall / Restore Original Game** option that restores every original file byte-for-byte while preserving your `SAVES\`.

---

## Installation (For Players)

1. Download **`RoadRash96-UX-Setup-v1.0.0.exe`** from the **[Latest Release](https://github.com/STJAMI/RoadRash96-UX-Patch/releases/latest)** page.
2. Run `RoadRash96-UX-Setup-v1.0.0.exe`.
3. Confirm the auto-detected Road Rash folder (or click **Browse** to select the folder containing your `ROADRASH.EXE`).
4. Choose your preferred options and click **Install UX Suite**.
5. Launch the game via **`RoadRash Launcher.exe`** (or run `ROADRASH.EXE` directly—all fixes load automatically).

### Default Controls

| Action | Keyboard (Classic 1996 Default) | XInput Gamepad (Modern Preset) |
|---|---|---|
| **Accelerate** | `Up Arrow` | `RT` or `A` |
| **Brake** | `Down Arrow` | `LT` or `B` |
| **Steer Left / Right** | `Left` / `Right Arrow` | `Left Stick` or `D-Pad` |
| **Lean Left / Right** | `Home` / `Page Up` | `Right Stick` or `L3` / `R3` |
| **Backhand (Left Punch)** | `Space` | `LB` |
| **Kick** | `Enter` | `Y` |
| **Swing (Right Punch / Weapon)** | `Insert` / `Numpad 0` | `X` |
| **Nitro Boost** | `N` | `RB` |
| **Dismount** | `D` | `Back / View` |
| **Pause** | `P` | `Start / Menu` |
| **Toggle Fullscreen / Windowed** | `Alt + Enter` | — |
| **Screenshot** | `PrintScreen` | — |
| **Exit Game** | `Alt + F4` | — |

---

## Uninstalling / Restoring Original Files

Run **`UX\Uninstall RoadRash UX.exe`** (from your game folder or Start Menu), or re-run `RoadRash96-UX-Setup-v1.0.0.exe` pointed at your game folder and click **Uninstall / Restore Original**.

- Restores your original `AWEMAN32.DLL` (and `ROADRASH.EXE` if No-CD patched) byte-for-byte.
- Restores any files archived in `_legacy_backup\`.
- Removes all added wrapper DLLs, configs, launcher, and shortcuts.
- **Never deletes `SAVES\`** so your career progress stays safe.

---

## Building from Source

### Prerequisites (Windows)
- 32-bit MinGW-w64 / TDM-GCC (`gcc -m32`)
- Windows built-in `.NET Framework 4.x` (`csc.exe` — already present on Windows 10/11)
- PowerShell 5.1+ with internet access (on first build, downloads pinned upstream `cnc-ddraw`, `IPXWrapper`, `TinySoundFont`, and `GeneralUser GS` into `vendor/`)

### Build Command
```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```
Output artifacts are created in `dist/`:
- `dist\RoadRash96-UX-Setup-v1.0.0.exe` — Single-file standalone installer ready for GitHub Releases
- `dist\SHA256SUMS.txt` — Verification checksum

---

## Credits & Third-Party Licenses

Our source code (`src/`, `config/`, `build.ps1`) is released under the **MIT License** ([LICENSE](LICENSE)).

This suite bundles and attributes the following open-source / freely redistributable projects (full license texts in [THIRD_PARTY_LICENSES/](THIRD_PARTY_LICENSES/)):

- **[cnc-ddraw](https://github.com/FunkyFr3sh/cnc-ddraw)** by FunkyFr3sh — MIT License
- **[IPXWrapper](https://github.com/solemnwarning/ipxwrapper)** by Daniel Collins — GPLv2 License
- **[TinySoundFont](https://github.com/schellingb/TinySoundFont)** by Bernhard Schelling — MIT License
- **[GeneralUser GS v1.471](https://schristiancollins.com/generaluser.php)** by S. Christian Collins — GeneralUser GS Free License
