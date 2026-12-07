#!/bin/zsh
# Builds and starts the game. Extra arguments go to the game, for example:
#   tools/run.sh --seed=42 --climate=harsh --style=mountains --size=small
set -e
source "${0:A:h}/env.sh"

dotnet build "$GAME/Banished2.csproj" --nologo -v quiet
[[ -d "$GAME/.godot" ]] || "$GODOT" --headless --path "$GAME" --import >/dev/null 2>&1
exec "$GODOT" --path "$GAME" -- "$@"
