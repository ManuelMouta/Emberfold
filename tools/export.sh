#!/bin/zsh
# Builds build/Emberfold.app: the game as a macOS application for this computer
# (signed ad hoc, not notarised). Needs the Godot 4.7.2 .NET macOS export
# template in ~/Library/Application Support/Godot/export_templates/4.7.2.stable.mono/.
set -e
source "${0:A:h}/env.sh"

dotnet build "$GAME/Emberfold.csproj" --nologo -v quiet
"$GODOT" --headless --path "$GAME" --import >/dev/null 2>&1
mkdir -p "$ROOT/build"
rm -rf "$ROOT/build/Emberfold.app"
"$GODOT" --headless --path "$GAME" --export-release macOS "$ROOT/build/Emberfold.app"
[[ -d "$ROOT/build/Emberfold.app" ]] || { echo "Export failed." >&2; exit 1; }

# Godot's own ad hoc signature writes entitlements that macOS cannot read, and the
# system kills the app at launch: sign again with Apple's tool.
codesign --force --deep --options runtime --sign - \
  --entitlements "$ROOT/tools/macos-entitlements.plist" "$ROOT/build/Emberfold.app"
codesign --verify --deep --strict "$ROOT/build/Emberfold.app"
echo "Built $ROOT/build/Emberfold.app"
