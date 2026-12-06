#!/bin/zsh
# Interface smoke test: walks through the menus, starts a game, saves, opens
# the pause and load screens and loads the save back. Screenshots go to out/.
# Ends with "TOUR ok" when everything worked.
set -e
source "${0:A:h}/env.sh"

mkdir -p "$ROOT/out"
dotnet build "$GAME/Banished2.csproj" --nologo -v quiet
[[ -d "$GAME/.godot" ]] || "$GODOT" --headless --path "$GAME" --import >/dev/null 2>&1
"$GODOT" --path "$GAME" -- --ui-tour --out="$ROOT/out" 2>&1 \
  | grep -E "^TOUR|^TIMING|ERROR|error|Exception" | tr '|' '\t'
