#!/bin/zsh
# Builds the game for Windows x86_64 from the Mac: build/windows/Emberfold/
# (the .exe, the .pck and the .NET folder, which must stay together) and the
# same folder zipped, to copy to the other computer. Needs the Godot 4.7.2 .NET
# Windows export templates (windows_release_x86_64.exe and its console wrapper)
# in ~/Library/Application Support/Godot/export_templates/4.7.2.stable.mono/.
# The first run also fetches the .NET win-x64 runtime from nuget.org.
set -e
source "${0:A:h}/env.sh"

OUT="$ROOT/build/windows"
ZIP="$ROOT/build/Emberfold-windows-x86_64.zip"

dotnet build "$GAME/Emberfold.csproj" --nologo -v quiet
"$GODOT" --headless --path "$GAME" --import >/dev/null 2>&1
rm -rf "$OUT" "$ZIP"
mkdir -p "$OUT/Emberfold"
"$GODOT" --headless --path "$GAME" --export-release "Windows Desktop" "$OUT/Emberfold/Emberfold.exe"

# Godot can report success and leave a part out.
for file in Emberfold.exe Emberfold.pck data_Emberfold_windows_x86_64/Emberfold.dll \
  data_Emberfold_windows_x86_64/Emberfold.Sim.dll data_Emberfold_windows_x86_64/coreclr.dll; do
  [[ -f "$OUT/Emberfold/$file" ]] || { echo "Export failed: $file is missing." >&2; exit 1; }
done

ditto -c -k --norsrc --noextattr --keepParent "$OUT/Emberfold" "$ZIP"
echo "Built $OUT/Emberfold and $ZIP"
