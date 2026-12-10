#!/bin/zsh
# Interface smoke test: walks through the menus, starts a game, checks the
# camera controls, saves, opens the pause and load screens and loads the save
# back. Screenshots go to out/. Ends with "TOUR ok" when everything worked.
# Uses its own save folder (out/saves) and settings file, never the player's.
set -e
source "${0:A:h}/env.sh"

mkdir -p "$ROOT/out"
rm -rf "$ROOT/out/saves" "$ROOT/out/tour-settings.cfg"
dotnet build "$GAME/Emberfold.csproj" --nologo -v quiet
[[ -d "$GAME/.godot" ]] || "$GODOT" --headless --path "$GAME" --import >/dev/null 2>&1
"$GODOT" --path "$GAME" -- --ui-tour --out="$ROOT/out" --saves="$ROOT/out/saves" --settings="$ROOT/out/tour-settings.cfg" "$@" 2>&1 \
  | grep -E "^TOUR|^TIMING|ERROR|error|Exception" | tr '|' '\t'
