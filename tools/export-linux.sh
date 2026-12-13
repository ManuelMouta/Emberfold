#!/bin/zsh
# Builds the game for Linux x86_64: build/linux/Emberfold/ (the binary, the .pck
# and the .NET folder, which must stay together) and the same folder as a
# .tar.gz, which keeps the binary executable (a zip made on the Mac may not).
# Runs on macOS or Linux. Needs the Godot 4.7.2 .NET Linux export templates
# (linux_release.x86_64) in Godot's export_templates/4.7.2.stable.mono/ folder:
# ~/Library/Application Support/Godot/ on macOS, ~/.local/share/godot/ on Linux.
# The first run also fetches the .NET linux-x64 runtime from nuget.org.
set -e
source "${0:A:h}/env.sh"

OUT="$ROOT/build/linux"
TAR="$ROOT/build/Emberfold-linux-x86_64.tar.gz"

dotnet build "$GAME/Emberfold.csproj" --nologo -v quiet
"$GODOT" --headless --path "$GAME" --import >/dev/null 2>&1 \
  || { echo "Godot failed to import the project. Run it again to see why: $GODOT --headless --path $GAME --import" >&2; exit 1; }
rm -rf "$OUT" "$TAR"
mkdir -p "$OUT/Emberfold"
"$GODOT" --headless --path "$GAME" --export-release "Linux" "$OUT/Emberfold/Emberfold.x86_64"

# Godot can report success and leave a part out.
for file in Emberfold.x86_64 Emberfold.pck data_Emberfold_linuxbsd_x86_64/Emberfold.dll \
  data_Emberfold_linuxbsd_x86_64/Emberfold.Sim.dll data_Emberfold_linuxbsd_x86_64/libcoreclr.so; do
  [[ -f "$OUT/Emberfold/$file" ]] || { echo "Export failed: $file is missing." >&2; exit 1; }
done
chmod +x "$OUT/Emberfold/Emberfold.x86_64"

# COPYFILE_DISABLE keeps macOS metadata files out of the archive.
COPYFILE_DISABLE=1 tar -czf "$TAR" -C "$OUT" Emberfold
echo "Built $OUT/Emberfold and $TAR"
