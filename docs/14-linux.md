# 14: Linux

> Status: prepared on 13 December 2026 (Phase 31, decision D74 of doc 05). Exported on an Ubuntu 24.04 x86_64 and a Bluefin 45 (Fedora Silverblue), and played on the latter (see below).

## Playing

Requirements: a 64-bit Linux distribution (x86_64) with glibc 2.28 or newer (for example Ubuntu 20.04, Debian 10, Fedora 29 or newer) and a graphics card with Vulkan, with up-to-date drivers. There is no need to install .NET or Godot.

1. Build the package, on the Mac or on Linux itself:

```bash
tools/export-linux.sh
```

2. Copy `build/Emberfold-linux-x86_64.tar.gz` to the Linux machine and extract it:

```bash
tar -xzf Emberfold-linux-x86_64.tar.gz
```

3. Open `Emberfold/Emberfold.x86_64`. The executable, the `.pck` and the `data_Emberfold_linuxbsd_x86_64` folder must stay together.

The package is a `.tar.gz` and not a `.zip` so that the executable keeps its execute permission. If it is lost, run `chmod +x Emberfold/Emberfold.x86_64`.

## Saves

| System | Folder |
|---|---|
| macOS | `~/Library/Application Support/Emberfold/saves` |
| Windows | `%APPDATA%\Emberfold\saves` |
| Linux | `~/.local/share/Emberfold/saves` (or `$XDG_DATA_HOME/Emberfold/saves`) |

The format is the same on all three systems: just copy the `.b2save` files. The settings (`settings.cfg`, in the folder above `saves`) belong to each computer.

## Building on Linux itself

Install the [.NET SDK 10](https://learn.microsoft.com/dotnet/core/install/linux) (package `dotnet-sdk-10.0` on Ubuntu and Fedora), [Godot 4.7.2 .NET version](https://godotengine.org/download/archive/4.7.2-stable/), Git and zsh. The scripts in `tools/` use zsh and work on Linux; Godot has no fixed location, so give its path in `GODOT`:

```bash
export GODOT=~/Godot_v4.7.2-stable_mono_linux_x86_64/Godot_v4.7.2-stable_mono_linux.x86_64
```

```bash
tools/test.sh
```

```bash
tools/run.sh
```

For `tools/export-linux.sh`, the Linux export templates (`linux_release.x86_64`) go in `~/.local/share/godot/export_templates/4.7.2.stable.mono/`.

The budgets were measured on an Apple M4; on another machine they may fail without there being an error in the code.

## Differences from macOS

- **Fonts:** Noto Sans for text and Noto Serif for titles; DejaVu Sans and DejaVu Serif if missing; otherwise, the system sans-serif and serif fonts (fontconfig). All of them have the symbols `▶ ◀ ‖ ✓ ◆ ○ ↑ ↓ −`.
- **Sound:** Godot uses PulseAudio (which PipeWire also serves) and falls back to ALSA. No code changes.
- **Renderer:** Vulkan, as on Windows; Godot falls back to OpenGL if it fails, and then the shaders may look different.

## Confirmed on a Linux machine

On 13 December 2026, on a Framework 13 with Bluefin 45 (Fedora Silverblue), AMD Radeon 780M and GNOME on Wayland:

- Vulkan 1.4 (RADV), Forward+. The window runs through XWayland, as is normal for Godot 4.7.
- Sound through PipeWire's PulseAudio.
- Noto Sans for text, serif for titles, correct symbols and no cut-off text.
- Option lists and boxes with the mouse, fullscreen turned on and off.
- Saving, quitting, reopening and loading.

## What is still to be confirmed

- NVIDIA and Intel cards, pure X11 and screen scales above 100%.
- Opening a save that came from the Mac.
- `tools/ui-tour.sh` in a real desktop environment: in two runs, different mouse checks failed each time (probably the real mouse or window focus interfering); the game played by hand had no problems.
