#!/bin/sh
# Verify an isolated Earth against a real host. Do not connect to the user's local room.
set -eu
cd "$(dirname "$0")/.."
out="$PWD/artifacts/room-check"
mkdir -p "$out"
work=$(mktemp -d "$out/probe.XXXXXXXX")
cleanup() {
  if [ -n "${server:-}" ]; then
    kill -TERM "$server" 2>/dev/null || true
    wait "$server" || true
  fi
  rm -r "$work"
}
trap cleanup EXIT
trap 'exit 1' INT TERM
port=$(python3 -c 'import socket
with socket.socket() as s:
    s.bind(("127.0.0.1",0))
    print(s.getsockname()[1])')
key=$(openssl rand -hex 24)
if [ "$#" = 0 ]; then
  dotnet build Planet/EarthB.Planet.csproj
  dotnet build src/Game.Server -c Release
  set -- "${GODOT:-godot}" --path Planet
  host=src/Game.Server/bin/Release/net10.0/EarthB.Server
else
  host="$(dirname "$1")/../Helpers/EarthB-Server"
fi
EARTHB_ROOM_KEY="$key" "$host" --urls "http://127.0.0.1:$port" --world "$work/planet.eb" &
server=$!
curl -fsS --noproxy '*' --retry 8 --retry-connrefused --retry-delay 1 --max-time 2 "http://127.0.0.1:$port/health" >/dev/null 2>"$work/curl.log" || {
  cat "$work/curl.log" >&2
  exit 1
}
kill -0 "$server"
EARTHB_TEST_INVITE="ws://127.0.0.1:$port/earth#$key" "$@" --resolution 1440x810 --audio-driver Dummy \
  --quit-after 1900 -- --multiplayer --capture="$out" >"$out/verify.log" 2>&1 || {
  tail -20 "$out/verify.log"
  exit 1
}
grep 'EARTH B MULTIPLAYER PASS' "$out/verify.log"
if grep -E '^ERROR:|^SCRIPT ERROR:|leaked at exit' "$out/verify.log"; then exit 1; fi
test -s "$work/planet.eb"
