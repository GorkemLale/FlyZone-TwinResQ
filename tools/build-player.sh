#!/usr/bin/env bash
# Builds the game as a player that runs without Unity.
# Usage: tools/build-player.sh [windows|linux]   (default windows; the editor must be closed)
# Output: Builds/Windows/ and Builds/FlyZone-TwinResQ-windows.zip, or Builds/Linux/. Builds/ is not committed.
set -uo pipefail
source "$(dirname "$0")/_unity.sh"
case "${1:-windows}" in
  windows) method=Windows; target=Win64; folder=Windows ;;
  linux) method=Linux; target=Linux64; folder=Linux ;;
  *) echo "Usage: $0 [windows|linux]" >&2; exit 2 ;;
esac
LOG="$ROOT/Logs/build-$folder.log"
"$UNITY" -batchmode -quit -projectPath "$ROOT" -buildTarget "$target" -executeMethod "FlyZone.EditorTools.PlayerBuilder.$method" -logFile "$LOG"
code=$?
if is_locked "$LOG"; then echo "Project is open in the Unity editor: close it, or use the menu FlyZone > Build there."; exit 4; fi
grep -E "\[FlyZone\] Player|error CS[0-9]+|^Error building Player" "$LOG" | sort -u
if [[ $code -ne 0 ]]; then echo "Build failed. Full log: $LOG"; exit 1; fi
if [[ $folder == Windows ]]; then
  cd "$ROOT/Builds" && rm -f FlyZone-TwinResQ-windows.zip
  if command -v zip >/dev/null; then
    # Debug folders are not for players.
    zip -qr FlyZone-TwinResQ-windows.zip Windows -x "*DoNotShip*" "*DontShipItWithYourGame*" && ls -lh FlyZone-TwinResQ-windows.zip
  fi
fi
