#!/bin/sh
# Local preview packages, built from the same session as the Unity player.
set -eu
cd "$(dirname "$0")/.."
out="$PWD/artifacts/history"
mkdir -p "$out"
records=$(mktemp -d "$out/replay.XXXXXX")
trap 'rm -rf "$records"' EXIT
dotnet run --project src/Experiments.Cli -c Release -- run --config configs/discovery.json \
  --seed 1001 --save-replay --out "$records"
set -- "$records"/discovery-1001-*
showcase=$1
dotnet run --project Unity/Verification -c Release -- check "$showcase"/replay-*-10000.json

publish_player() {
  dotnet publish src/Game.Desktop -c Release -r "$1" --self-contained true -o "$2" \
    -p:ShowcaseDirectory="$showcase" -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true \
    -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false
}

if [ "$(uname -s)" = Darwin ]; then
  app="$out/Earth B.app"
  mkdir -p "$app/Contents/MacOS"
  cp scripts/Info.plist "$app/Contents/Info.plist"
  publish_player osx-arm64 "$app/Contents/MacOS"
  plutil -lint "$app/Contents/Info.plist"
  codesign --force --sign - "$app"
  codesign --verify --strict "$app"
  ditto -c -k --keepParent "$app" "$out/EarthB-macOS-arm64.zip"
fi
publish_player win-x64 "$out/Windows"
(cd "$out/Windows" && zip -q -j "$out/EarthB-windows-x64.zip" EarthB.exe)
