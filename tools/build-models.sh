#!/bin/zsh
# Rebuilds the modelled meshes (src/Game/models/*.mdl) with Blender.
# Only needed after changing tools/art/*.py: the .mdl files are committed.
set -e
cd "$(dirname "$0")/.."
BLENDER="${BLENDER:-/Applications/Blender.app/Contents/MacOS/Blender}"
for script in tools/art/*.py; do
  "$BLENDER" --background --factory-startup --python "$script" -- src/Game/models 2>&1 | grep -E "^MODEL|Error|error|Traceback|File \"" || true
done
