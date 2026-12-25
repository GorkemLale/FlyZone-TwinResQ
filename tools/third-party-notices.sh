#!/usr/bin/env bash
# Prints the licences of the work of others inside a built Windows player, taken from the packages its libraries come from.
# Usage: tools/third-party-notices.sh Builds/Windows > THIRD-PARTY-NOTICES.txt
# Fails when a library has no known package or a package has no licence, so that nothing slips into a download unnoticed.
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
PLAYER="$(cd "${1:?Usage: $0 <player folder>}" && pwd)"
CACHE="$ROOT/Library/PackageCache"
version=$(sed -n 's/^m_EditorVersion: *//p' "$ROOT/ProjectSettings/ProjectVersion.txt" | tr -d '\r')

packages=$(for dll in "$PLAYER"/*_Data/Managed/*.dll; do
  name=$(basename "$dll" .dll)
  case $name in
    UnityEngine.UI) ;;                                                             # a package, despite its name
    FlyZone.* | UnityEngine | UnityEngine.* | System | System.* | mscorlib | netstandard | Mono.Security) continue ;;  # ours; the engine's
  esac
  found=$( (grep -rlE "\"name\": *\"$name\"" --include='*.asmdef' "$CACHE" || true; find "$CACHE" -name "$name.dll") | sed "s|^$CACHE/||; s|/.*||" | sort -u)
  [[ -n $found ]] || { echo "No package for $name.dll: whose is it, and under which licence?" >&2; exit 1; }
  echo "$found"
done | sort -u)

cat <<EOT
FlyZone-TwinResQ: the work of others inside the game

The game's own code is under the MIT License, its texts, pictures, models and sounds are under CC BY 4.0
(https://creativecommons.org/licenses/by/4.0/). This file is about everything else in the download.

Unity $version: the engine, with the Mono runtime. (c) Unity Technologies. Unity lists the notices for it at
  https://unity.com/releases/editor/whats-new/$version under "Third Party Notices", file "Player Windows Mono".
Noto Sans Arabic: (c) Google LLC, SIL Open Font License 1.1. The full text is in LICENSE-NotoSansArabic.txt.
NSIS 3, the small unpacker of the one-file download: (c) its contributors, zlib/libpng licence; its LZMA module is under
  the Common Public License 1.0 with an exception for installers. https://nsis.sourceforge.io/License

The packages, each with its licence and the notices for what it contains:
EOT
for package in $packages; do
  folder="$CACHE/$package"; id=${package%@*}
  licence=$(find "$folder" -maxdepth 1 -iname 'licen[sc]e.md' | head -1)
  [[ -n $licence ]] || licence="$ROOT/LICENSES/$id.txt"
  [[ -f $licence ]] || { echo "No licence text for $id: put it into LICENSES/$id.txt." >&2; exit 1; }
  number=$(sed -n 's/^ *"version": *"\([^"]*\)".*/\1/p' "$folder/package.json" | head -1)
  printf '\n%s\n%s %s\n%s\n\n' "$(printf '=%.0s' {1..100})" "$id" "$number" "$(printf '=%.0s' {1..100})"
  tr -d '\r' < "$licence"
  find "$folder" -maxdepth 1 -iname 'third*party*notices.md' | while read -r notices; do printf '\n\n'; tr -d '\r' < "$notices"; done
  echo
done
