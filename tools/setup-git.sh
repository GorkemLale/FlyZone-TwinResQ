#!/usr/bin/env bash
# One-time per clone: registers UnityYAMLMerge as the merge driver for scenes/prefabs.
# Usage: tools/setup-git.sh [path-to-UnityYAMLMerge]
set -euo pipefail
ver=$(sed -n 's/^m_EditorVersion: //p' "$(git rev-parse --show-toplevel)/ProjectSettings/ProjectVersion.txt")
default_linux="$HOME/Unity/Hub/Editor/$ver/Editor/Data/Tools/UnityYAMLMerge"
default_win="/c/Program Files/Unity/Hub/Editor/$ver/Editor/Data/Tools/UnityYAMLMerge.exe"
tool="${1:-}"
if [[ -z "$tool" ]]; then
  if [[ -x "$default_linux" ]]; then tool="$default_linux"; else tool="$default_win"; fi
fi
[[ -e "$tool" ]] || { echo "UnityYAMLMerge not found at: $tool (pass the path as an argument)"; exit 1; }
git config merge.unityyamlmerge.name "UnityYAMLMerge"
git config merge.unityyamlmerge.driver "\"$tool\" merge -h -p --force %O %B %A %A"
git config merge.unityyamlmerge.recursive binary
git config mergetool.unityyamlmerge.cmd "\"$tool\" merge -p \"\$BASE\" \"\$REMOTE\" \"\$LOCAL\" \"\$MERGED\""
git config mergetool.unityyamlmerge.trustExitCode false
echo "UnityYAMLMerge configured: $tool"
