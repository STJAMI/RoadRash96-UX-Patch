# Road Rash (1996) — Windows 10/11 UX Enhancement Suite

[![Release](https://img.shields.io/github/v/release/STJAMI/RoadRash96-UX-Patch?color=eca220&style=flat-square)](https://github.com/STJAMI/RoadRash96-UX-Patch/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/STJAMI/RoadRash96-UX-Patch/total?color=2ea043&style=flat-square)](https://github.com/STJAMI/RoadRash96-UX-Patch/releases)
[![Build](https://img.shields.io/github/actions/workflow/status/STJAMI/RoadRash96-UX-Patch/build.yml?branch=main&style=flat-square&label=CI%20Build)](https://github.com/STJAMI/RoadRash96-UX-Patch/actions)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg?style=flat-square)](LICENSE)
[![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011-0078D6?style=flat-square)](#installation-for-players)

A zero-redesign User Experience enhancement suite and single-file Windows installer for the original 1996 Windows 95 PC release of **Road Rash**.

Keeps your original `ROADRASH.EXE`, artwork, menus, audio, and gameplay **100% authentic** while fixing every major modern Windows 10/11 compatibility and usability pain point—with **1-click Uninstall / Restore Original Game**.

> **Legal Notice:** This project contains **zero copyrighted Electronic Arts game files**. You must own and supply your own original Road Rash (1996 PC) installation.

---

## Vanilla Windows 11 vs. UX Enhancement Suite

| Experience | Original 1996 Game on Windows 11 | With RoadRash96-UX-Patch |
|---|---|---|
| **Colors & Display** | 256-color rainbow palette bugs, jarring `640×480` mode-switch flicker, stretched 16:9 | Crisp **4:3 Borderless Fullscreen**, sharp upscaling shaders, `Alt+Enter` Windowed toggle |
| **In-Race Music & Audio** | Thin Microsoft GS Wavetable Synth + Windows MIDI volume bug breaks SFX/menu volume | Built-in **TinySoundFont + GeneralUser GS v1.471** rock soundbank with isolated volume mixer |
| **Controllers** | Legacy Win95 joystick API only (modern Xbox/PlayStation pads don't map right) | Hot-pluggable **XInput Gamepad** support working simultaneously with authentic 1996 keyboard |
| **`Alt+F4` & `Alt+Tab`** | Original game swallows `Alt+F4`/`WM_CLOSE` and blocks `Alt+Tab` | Instant clean **`Alt+F4`** / Window `X` exit + smooth **`Alt+Tab`** |
| **Portability & Long Paths** | Hardcoded `HKLM` registry path (needs Admin) + 1996 crash in deep folder paths (>55 chars) | **Portable `HKCU` mode** (no Admin), dynamic folder path + **long-path overflow fix** |
| **Saves & Languages** | Saves scattered in root folder; locked to Windows locale | Dedicated **`SAVES\`** folder with 3-slot rolling auto-backups + **5-language switcher** |
| **LAN Multiplayer** | Broken (IPX removed after Windows XP) | **IPXWrapper v0.8.0** restores Mano-a-Mano over modern UDP |

---

## Screenshots

| 1-Click Reversible Installer | Lightweight Pre-Launch Settings Utility |
| :---: | :---: |
| ![Installer UI](docs/installer-preview.png) | ![Launcher UI](docs/launcher-preview.png) |

---

## Installation (For Players)

1. Download **`RoadRash96-UX-Setup-v1.0.0.exe`** from the **[Latest Release](https://github.com/STJAMI/RoadRash96-UX-Patch/releases/latest)** page.
2. Run `RoadRash96-UX-Setup-v1.0.0.exe`.
3. Confirm the auto-detected Road Rash folder (or click **Browse** to select the folder containing your `ROADRASH.EXE`).
4. Pick your options (SoundFont, shortcuts, optional legacy clutter archive, optional safe v1.0A No-CD patch) and click **Install UX Suite**.
5. Launch via **`RoadRash Launcher.exe`** (or run `ROADRASH.EXE` directly—all fixes load automatically).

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

*(Optional **Modern Arrows** and **Modern WASD** keyboard presets are available in `RoadRash Launcher.exe`.)*

---

## Uninstalling / Restoring Original Files

Run **`UX\Uninstall RoadRash UX.exe`** (from your game folder or Start Menu), or re-run `RoadRash96-UX-Setup-v1.0.0.exe` pointed at your game folder and click **Uninstall / Restore Original**.

- Restores your original `AWEMAN32.DLL` (and `ROADRASH.EXE` if No-CD patched) byte-for-byte.
- Restores any files archived in `_legacy_backup\`.
- Removes all added wrapper DLLs, configs, launcher, and shortcuts.
- **Never deletes `SAVES\`** so your career progress stays safe.

---

## Security & Transparent Builds

- **100% Open Source & Reproducible:** Every line of our hook DLL (`src/aweman32/roadrash_ux.c`), launcher (`src/launcher/RoadRashLauncher.cs`), and installer (`src/installer/RoadRashInstaller.cs`) is public and built transparently by [GitHub Actions CI](https://github.com/STJAMI/RoadRash96-UX-Patch/actions).
- **Checksums:** Every release includes `SHA256SUMS.txt` so you can verify your download with `Get-FileHash RoadRash96-UX-Setup-v1.0.0.exe -Algorithm SHA256`.
- **SmartScreen Note:** Because this is a free, unsigned open-source indie release, Windows SmartScreen may show *"Windows protected your PC"* on first run. Click **More info → Run anyway**, or build it yourself from source below.

---

## Building from Source

### Prerequisites (Windows)
- 32-bit MinGW-w64 / TDM-GCC (`gcc -m32`)
- Windows built-in `.NET Framework 4.x` (`csc.exe` — already present on Windows 10/11)
- PowerShell 5.1+ with internet access (downloads pinned upstream `cnc-ddraw`, `IPXWrapper`, `TinySoundFont`, and `GeneralUser GS` into `vendor/`)

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```
Output artifacts are created in `dist/`:
- `dist\RoadRash96-UX-Setup-v1.0.0.exe`
- `dist\SHA256SUMS.txt`

---

## Credits & Third-Party Licenses

Our source code (`src/`, `config/`, `build.ps1`) is released under the **MIT License** ([LICENSE](LICENSE)).

This suite bundles and attributes the following open-source / freely redistributable projects (full license texts in [THIRD_PARTY_LICENSES/](THIRD_PARTY_LICENSES/)):

- **[cnc-ddraw](https://github.com/FunkyFr3sh/cnc-ddraw)** by FunkyFr3sh — MIT License
- **[IPXWrapper](https://github.com/solemnwarning/ipxwrapper)** by Daniel Collins — GPLv2 License
- **[TinySoundFont](https://github.com/schellingb/TinySoundFont)** by Bernhard Schelling — MIT License
- **[GeneralUser GS v1.471](https://schristiancollins.com/generaluser.php)** by S. Christian Collins — GeneralUser GS Free License
