#!/bin/sh
# Export the live globe. The independent history player is started with H.
set -eu
cd "$(dirname "$0")/.."
out="$PWD/artifacts"
engine=${GODOT:-godot}
"$engine" --headless --version | grep -q '^4\.5\.1\.stable\.mono' || {
  echo 'Set GODOT to the Godot 4.5.1 .NET executable.' >&2
  exit 1
}
if [ "${1:-}" != "--reuse-history" ]; then ./scripts/package-history.sh; fi
mkdir -p "$out"
build=$(mktemp -d "$out/planet.XXXXXXXX")
dotnet build Planet/EarthB.Planet.csproj
"$engine" --headless --path "$PWD/Planet" --import
export_player() {
  log="$out/export-$1.log"
  "$engine" --headless --path "$PWD/Planet" --export-release "$1" "$2" >"$log" 2>&1 || {
    tail -40 "$log" >&2
    return 1
  }
  # Some missing .NET dependencies are reported without setting the editor's exit code.
  if grep -E '^ERROR:|^SCRIPT ERROR:' "$log" >&2; then return 1; fi
  test -e "$2"
}

notices() {
  mkdir -p "$1/Licenses"
  cp docs/licenses/*.txt docs/visuals.md docs/terrain.md docs/atlas.sha256 "$1/Licenses/"
  if [ -n "${DOTNET_ROOT:-}" ]; then
    cp "$DOTNET_ROOT/LICENSE.txt" "$1/Licenses/dotnet.txt"
    cp "$DOTNET_ROOT/ThirdPartyNotices.txt" "$1/Licenses/dotnet-third-party.txt"
  fi
}

if [ "$(uname -s)" = Darwin ]; then
  app="$build/Earth B.app"
  export_player macOS "$app"
  test -f "$app/Contents/Resources/data_EarthB.Planet_macos_arm64/EarthB.Planet.dll"
  mkdir -p "$app/Contents/Helpers"
  cp "$out/history/Earth B.app/Contents/MacOS/EarthB" "$app/Contents/Helpers/EarthB-History"
  notices "$app/Contents/Resources"
  codesign --force --sign - "$app/Contents/Helpers/EarthB-History"
  codesign --force --sign - "$app"
  codesign --verify --deep --strict "$app"
  ditto -c -k --keepParent "$app" "$build/EarthB-macOS-arm64.zip"
fi

mkdir -p "$build/Windows"
export_player Windows "$build/Windows/EarthB.exe"
test -f "$build/Windows/data_EarthB.Planet_windows_x86_64/EarthB.Planet.dll"
cp "$out/history/Windows/EarthB.exe" "$build/Windows/EarthB-History.exe"
notices "$build/Windows"
(cd "$build/Windows" && zip -q -r "$build/EarthB-windows-x64.zip" .)
(cd "$build" && shasum -a 256 EarthB-*.zip > SHA256SUMS && shasum -a 256 -c SHA256SUMS)

# Keep the last successful packages available until their replacements have passed the checks.
for name in "Earth B.app" Windows EarthB-macOS-arm64.zip EarthB-windows-x64.zip SHA256SUMS; do
  if [ ! -e "$build/$name" ]; then continue; fi
  if [ -e "$out/$name" ]; then
    mkdir -p "$build/previous"
    mv "$out/$name" "$build/previous/"
  fi
  mv "$build/$name" "$out/"
done
if [ -d "$build/previous" ]; then
  echo "Previous build retained at $build/previous"
else
  rmdir "$build"
fi
