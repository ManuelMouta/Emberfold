#!/bin/zsh
# Rendering benchmark: opens the game, measures fixed camera views, then
# photographs every season and both overlays, and quits. Screenshots go to out/.
#   tools/bench-render.sh                        (2560x1440)
#   tools/bench-render.sh 3024x1964
#   tools/bench-render.sh 2560x1440 --render-scale=2   (push the GPU off the 120 Hz cap)
# Engine errors (shader compilation, scripts) are printed too: an empty
# error list is part of a passing run.
set -e
source "${0:A:h}/env.sh"

SIZE="${1:-2560x1440}"
shift $(( $# > 0 ? 1 : 0 ))
mkdir -p "$ROOT/out"
dotnet build "$GAME/Banished2.csproj" --nologo -v quiet
[[ -d "$GAME/.godot" ]] || "$GODOT" --headless --path "$GAME" --import >/dev/null 2>&1
"$GODOT" --path "$GAME" -- --bench --window="$SIZE" --out="$ROOT/out" --saves="$ROOT/out/saves" "$@" 2>&1 \
  | grep -E "^BENCH|ERROR|error|Exception" | tr '|' '\t'
