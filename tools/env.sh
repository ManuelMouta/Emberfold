#!/bin/zsh
# Shared settings for the scripts in this folder. Source it, do not run it.

ROOT="${0:A:h:h}"
GAME="$ROOT/src/Game"
if [[ "$(uname)" == Linux ]]; then
  # No standard place on Linux: the GODOT variable, or a godot-mono or godot command on the PATH.
  GODOT="${GODOT:-${commands[godot-mono]:-${commands[godot]}}}"
else
  GODOT="${GODOT:-/Applications/Godot_mono.app/Contents/MacOS/Godot}"
fi

# Godot needs to find the .NET SDK, which Homebrew installs outside the default path.
export PATH="/opt/homebrew/bin:$PATH"
if [[ -z "$DOTNET_ROOT" && -d /opt/homebrew/opt/dotnet/libexec ]]; then
  export DOTNET_ROOT=/opt/homebrew/opt/dotnet/libexec
fi

if [[ ! -x "$GODOT" && "$(uname)" == Linux ]]; then
  echo "Godot 4.7.2 (.NET) not found. Set GODOT to the path of Godot_v4.7.2-stable_mono_linux.x86_64." >&2
  return 1 2>/dev/null || exit 1
elif [[ ! -x "$GODOT" ]]; then
  echo "Godot (.NET) not found at $GODOT. Install it with: brew install --cask godot-mono --skip-cask-deps" >&2
  return 1 2>/dev/null || exit 1
fi
