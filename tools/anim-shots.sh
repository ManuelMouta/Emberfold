#!/bin/zsh
# How people move, without playing: pose sheets (one movement per row, eight
# points of its cycle) and a short film, in out/anim/.
#   tools/anim-shots.sh [NAME]      e.g. tools/anim-shots.sh before
# The film needs ffmpeg to become an .mp4; without it the .avi is left.
set -e
source "${0:A:h}/env.sh"

OUT="$ROOT/out/anim/${1:-now}"
mkdir -p "$OUT"
dotnet build "$GAME/Emberfold.csproj" --nologo -v quiet
[[ -d "$GAME/.godot" ]] || "$GODOT" --headless --path "$GAME" --import >/dev/null 2>&1

"$GODOT" --path "$GAME" --resolution 1800x1400 -- --stage=sheet --out="$OUT" 2>&1 | grep -E "ERROR|error|Exception" || true
# 30 frames a second, five seconds; fixed steps, so the film does not depend on how fast it renders.
"$GODOT" --path "$GAME" --resolution 1600x760 --write-movie "$OUT/film.avi" --fixed-fps 30 --quit-after 150 -- --stage=film --out="$OUT" 2>&1 \
  | grep -E "ERROR|error|Exception" || true
if command -v ffmpeg >/dev/null && [[ -f "$OUT/film.avi" ]]; then
  ffmpeg -y -loglevel error -i "$OUT/film.avi" -an -c:v libx264 -pix_fmt yuv420p -crf 20 "$OUT/film.mp4" && rm "$OUT/film.avi"
fi
ls "$OUT"
