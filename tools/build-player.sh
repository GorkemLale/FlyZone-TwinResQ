#!/usr/bin/env bash
# Builds the game as a player that runs without Unity.
# Usage: tools/build-player.sh [windows|linux]   (default windows; the editor must be closed)
# Output: Builds/School/ (the game in one .exe and the teacher's guide), Builds/FlyZone-TwinResQ-windows.zip and
# Builds/Windows/, or Builds/Linux/. Builds/ is not committed. The one .exe needs makensis (NSIS) or Docker.
set -uo pipefail
source "$(dirname "$0")/_unity.sh"
case "${1:-windows}" in
  windows) method=Windows; target=Win64; folder=Windows ;;
  linux) method=Linux; target=Linux64; folder=Linux ;;
  *) echo "Usage: $0 [windows|linux]" >&2; exit 2 ;;
esac
PLAYER=FlyZone-TwinResQ
LOG="$ROOT/Logs/build-$folder.log"
"$UNITY" -batchmode -quit -projectPath "$ROOT" -buildTarget "$target" -executeMethod "FlyZone.EditorTools.PlayerBuilder.$method" -logFile "$LOG"
code=$?
if is_locked "$LOG"; then echo "Project is open in the Unity editor: close it, or use the menu FlyZone > Build there."; exit 4; fi
grep -E "\[FlyZone\] Player|error CS[0-9]+|^Error building Player" "$LOG" | sort -u
if [[ $code -ne 0 ]]; then echo "Build failed. Full log: $LOG"; exit 1; fi
if [[ $folder == Windows ]]; then
  cp "$ROOT/docs/classroom/ogretmen-kilavuzu.pdf" "$ROOT/LICENSE" "$ROOT/Builds/Windows/"
  # The Arabic font's licence has to travel with the font.
  cp "$ROOT/Assets/ThirdParty/NotoSansArabic/OFL.txt" "$ROOT/Builds/Windows/LICENSE-NotoSansArabic.txt"
  # So do the licences of the packages whose libraries are in the player.
  "$ROOT/tools/third-party-notices.sh" "$ROOT/Builds/Windows" > "$ROOT/Builds/Windows/THIRD-PARTY-NOTICES.txt" ||
    { echo "Something in the player has no licence text, see above."; exit 1; }
  # One folder with the game, the licences and the teacher's guide: what a class needs, ready to unpack.
  cd "$ROOT/Builds" && rm -f FlyZone-TwinResQ-windows.zip
  if command -v zip >/dev/null; then
    pack=$(mktemp -d) && ln -s "$ROOT/Builds/Windows" "$pack/FlyZone-TwinResQ"
    # Debug folders are not for players.
    (cd "$pack" && zip -qr "$ROOT/Builds/FlyZone-TwinResQ-windows.zip" FlyZone-TwinResQ -x "*DoNotShip*" "*DontShipItWithYourGame*") && ls -lh FlyZone-TwinResQ-windows.zip
    rm "$pack/FlyZone-TwinResQ" && rmdir "$pack"
  fi
  # The game in one .exe: a double click unpacks it once and starts it.
  guid=$(sed -n 's/^build-guid=//p' "$ROOT/Builds/Windows/${PLAYER}_Data/boot.config" | tr -d '\r')
  mkdir -p "$ROOT/Builds/School" && cp "$ROOT/docs/classroom/ogretmen-kilavuzu.pdf" "$ROOT/Builds/School/"
  pack_one() { "$@" -V2 -NOCD $icon -DGAME=Builds/Windows -DOUT="Builds/School/$PLAYER.exe" -DBUILD="$guid" tools/windows-one-file.nsi; }
  cd "$ROOT"; icon=
  if command -v makensis >/dev/null; then pack_one makensis
  elif command -v docker >/dev/null; then
    printf 'FROM ubuntu:24.04\nRUN apt-get update && apt-get install -y --no-install-recommends nsis icoutils\n' | docker build -q -t flyzone-nsis - >/dev/null &&
      box=(docker run --rm --network none --user "$(id -u):$(id -g)" -v "$ROOT:/w" -w /w flyzone-nsis) &&
      "${box[@]}" wrestool -x -t14 "Builds/Windows/$PLAYER.exe" -o Builds/icon.ico && icon=-DICON=Builds/icon.ico && pack_one "${box[@]}" makensis
  else echo "No makensis and no Docker: Builds/School has no single .exe. Use the zip."; exit 0; fi || { echo "Packing the single .exe failed."; exit 1; }
  ls -lh "Builds/School/$PLAYER.exe"
fi
