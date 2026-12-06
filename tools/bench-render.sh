#!/bin/zsh
# Rendering benchmark: opens the game, measures five fixed camera views and
# quits. Screenshots go to out/. Optional argument: window size in pixels.
#   tools/bench-render.sh            (2560x1440)
#   tools/bench-render.sh 3024x1964
set -e
source "${0:A:h}/env.sh"

SIZE="${1:-2560x1440}"
mkdir -p "$ROOT/out"
dotnet build "$GAME/Banished2.csproj" --nologo -v quiet
[[ -d "$GAME/.godot" ]] || "$GODOT" --headless --path "$GAME" --import >/dev/null 2>&1
"$GODOT" --path "$GAME" -- --bench --size="$SIZE" --out="$ROOT/out" 2>&1 | grep "^BENCH" | tr '|' '\t'
