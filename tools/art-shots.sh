#!/bin/zsh
# Close photographs of the world without the interface, to judge models,
# materials and light: out/bench-arte-*.png. Takes under a minute.
#   tools/art-shots.sh [WIDTHxHEIGHT]
set -e
"${0:A:h}/bench-render.sh" "${1:-1920x1080}" --art
