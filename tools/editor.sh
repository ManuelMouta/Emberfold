#!/bin/zsh
# Opens the project in the Godot editor with the environment it needs to
# find the .NET SDK. Opening Godot from the Finder may not find it.
set -e
source "${0:A:h}/env.sh"

exec "$GODOT" --editor --path "$GAME"
