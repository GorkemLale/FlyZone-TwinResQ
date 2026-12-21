#!/usr/bin/env bash
# Opens the project in batch mode, lets scripts compile, and lists compiler errors.
# Usage: tools/compile-check.sh        Exit: 0 clean, 1 compile errors, 4 project open in the editor.
# If the editor is open, read its log instead: ~/.config/unity3d/Editor.log (Linux),
# %LOCALAPPDATA%\Unity\Editor\Editor.log (Windows).
set -uo pipefail
source "$(dirname "$0")/_unity.sh"
LOG="$ROOT/Logs/compile.log"
"$UNITY" -batchmode -nographics -quit -projectPath "$ROOT" -logFile "$LOG"
if is_locked "$LOG"; then echo "Project is open in the Unity editor: read ~/.config/unity3d/Editor.log instead."; exit 4; fi
# C# errors, plus asmdef problems and the batch-mode summary line that Unity prints without "error CS".
errors=$(grep -E "error CS[0-9]+|Assembly has duplicate references|Scripts have compiler errors" "$LOG" | sort -u)
if [[ -n "$errors" ]]; then echo "$errors"; echo "--- $(echo "$errors" | wc -l) compiler error(s). Full log: $LOG"; exit 1; fi
warn=$(grep -cE "warning CS[0-9]+" "$LOG" || true)
echo "Compile clean ($warn warning lines). Log: $LOG"
