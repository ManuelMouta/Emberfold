#!/bin/zsh
# Builds build/Banished2.app: the game as a macOS application for this computer
# (signed ad hoc, not notarised). Needs the Godot 4.7.2 .NET macOS export
# template in ~/Library/Application Support/Godot/export_templates/4.7.2.stable.mono/.
set -e
source "${0:A:h}/env.sh"

dotnet build "$GAME/Banished2.csproj" --nologo -v quiet
"$GODOT" --headless --path "$GAME" --import >/dev/null 2>&1
mkdir -p "$ROOT/build"
rm -rf "$ROOT/build/Banished2.app"
"$GODOT" --headless --path "$GAME" --export-release macOS "$ROOT/build/Banished2.app"
[[ -d "$ROOT/build/Banished2.app" ]] || { echo "Export failed." >&2; exit 1; }

# Godot's own ad hoc signature writes entitlements that macOS cannot read, and the
# system kills the app at launch: sign again with Apple's tool.
codesign --force --deep --options runtime --sign - \
  --entitlements "$ROOT/tools/macos-entitlements.plist" "$ROOT/build/Banished2.app"
codesign --verify --deep --strict "$ROOT/build/Banished2.app"
echo "Built $ROOT/build/Banished2.app"
