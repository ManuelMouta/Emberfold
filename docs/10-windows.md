# 10: Windows

> Status: prepared on the Mac on 8 December 2026 (Phase 23, decision D65 of doc 05). **It has not yet been run on a Windows machine.**

## Playing

Requirements: 64-bit Windows 10 or 11 (x86_64) and a graphics card with Vulkan or Direct3D 12, with up-to-date drivers. There is no need to install .NET or Godot.

1. On the Mac, build the package:

```bash
tools/export-windows.sh
```

2. Copy `build/Emberfold-windows-x86_64.zip` to the Windows machine and extract **everything**.
3. Open `Emberfold\Emberfold.exe`. The `.exe`, the `.pck` and the `data_Emberfold_windows_x86_64` folder must stay together.

The `.exe` is not signed: SmartScreen warns the first time ("More info" → "Run anyway").

## Saves

| System | Folder |
|---|---|
| macOS | `~/Library/Application Support/Emberfold/saves` |
| Windows | `%APPDATA%\Emberfold\saves` |

The format is the same: just copy the `.b2save` files from one folder to the other. Both computers must have the same version of the game, or the destination a newer one. The settings (`settings.cfg`, in the folder above `saves`) belong to each computer.

A file saved on the Mac before Phase 23 may have a character in its name that Windows does not accept (`< > : " | ? *`): rename it when copying, and the game will open it all the same.

## Building on Windows itself (optional)

Only needed to work on the code. Install the [.NET SDK 10](https://dotnet.microsoft.com/download), [Godot 4.7.2 .NET version](https://godotengine.org/download/windows/) and Git. The scripts in `tools/` are for macOS; on Windows use the commands below (PowerShell, in the project folder). Adjust the Godot path.

Build, test and check the budgets (what `tools/test.sh` does):

```powershell
dotnet build Emberfold.sln -c Release
```

```powershell
dotnet test src/Sim.Tests -c Release --no-build
```

```powershell
dotnet run -c Release --no-build --project src/Sim.Bench -- --check
```

The budgets were measured on an Apple M4; on another machine they may fail without there being an error in the code.

Playing from the code (what `tools/run.sh` does). The second line is only needed the first time and after changing game files:

```powershell
dotnet build src/Game/Emberfold.csproj
```

```powershell
& "C:\Godot\Godot_v4.7.2-stable_mono_win64_console.exe" --headless --path src/Game --import
```

```powershell
& "C:\Godot\Godot_v4.7.2-stable_mono_win64_console.exe" --path src/Game
```

## Confirming that the simulation is the same on both computers

Run on both, at the same commit, and compare. Only the first line (system and processor) may differ.

```bash
dotnet run -c Release --project src/Sim.Bench -- --fingerprint
```

On the Mac, on 8 December 2026, the runs on ARM64 and on x64 (with Rosetta) gave the same 28 values: new maps, six years of play in three climates, and the v37 reference save loaded and continued. CI runs this fingerprint on Linux, Windows and macOS on every pull request: the lines must be equal on all three systems.

## Reporting a test on Windows

Playing the exported version does not require installing anything. For the report, create a new issue with the "Windows test report" template (issue #1) and fill in the list as each point is confirmed.

Anyone with the repository cloned can run, in PowerShell from the project root:

```powershell
powershell -ExecutionPolicy Bypass -File tools\check-windows.ps1
```

The script takes a few minutes (it builds in Release, runs the tests and the fingerprint) and leaves everything in `windows-check.txt`: Windows version, graphics card and driver, screen size and scale, game commit and the outputs. Paste the contents of that file into the report. Without the .NET SDK the script limits itself to collecting data about the computer and says what was left unrun.

The interface tour also runs on Windows (it is what `tools/ui-tour.sh` does on the Mac) and prints three lines designed for this report: `TOUR|platform` (system, rendering driver and graphics adapter, sound driver, window and screen size, and scale), `TOUR|fonts` (the glyphs of the symbols and accented letters missing from the fonts, if any are missing) and `TOUR|fullscreen` (fullscreen turned on and off). On Windows:

```powershell
& "C:\Godot\Godot_v4.7.2-stable_mono_win64_console.exe" --path src/Game -- --ui-tour --out=out --saves=out/saves --settings=out/tour-settings.cfg
```

## What is still to be confirmed on a Windows machine

- The game starts and draws as on the Mac (Vulkan; Godot falls back to Direct3D 12 or OpenGL if it fails, and with OpenGL the shaders may look different). To be confirmed by eye, with the driver and adapter that `TOUR|platform` prints.
- Sound. To be confirmed by ear; the tour confirms that the sound reaches the mixer (`TOUR|sound`).
- Fonts: Segoe UI for text and Georgia for titles. The glyphs are confirmed by `TOUR|fonts`; check by eye (in the tour's screenshots) that nothing is cut off and that the symbols `▶ ◀ ‖ ✓ ◆ ○ ↑ ↓ −` appear.
- Mouse and keyboard. On a trackpad, Windows may treat a two-finger swipe as scroll (zoom) instead of moving the map; the right button drags the map in any case. Synthetic events are confirmed by the tour; real gestures only on hardware.
- Fullscreen and screen scales (125%, 150%). `TOUR|fullscreen` turns fullscreen on and off; the scales are confirmed by eye.
- Saving, quitting, loading again and opening a save that came from the Mac. The tour saves and loads its own save; the copy from the Mac remains to be confirmed.
- The tests, the budgets and the fingerprint on a real x64 processor. Tests and fingerprint also run in CI on Windows; the budgets still run only on the development Mac; the fingerprint on a real Windows machine is still to be compared.
