#!/usr/bin/env bash
# Runs Unity tests in batch mode. Usage: tools/run-tests.sh [EditMode|PlayMode] [extra Unity args...]
# Exit: 0 pass, 2 test failures, 3 run/compile error, 4 project open in the editor.
set -uo pipefail
source "$(dirname "$0")/_unity.sh"
PLATFORM="${1:-EditMode}"; shift || true
LOWER=$(echo "$PLATFORM" | tr '[:upper:]' '[:lower:]')
RESULTS="$ROOT/TestResults/$LOWER.xml"; LOG="$ROOT/Logs/test-$LOWER.log"
rm -f "$RESULTS"
"$UNITY" -batchmode -nographics -projectPath "$ROOT" -runTests -testPlatform "$PLATFORM" \
  -testResults "$RESULTS" -logFile "$LOG" "$@"
code=$?
if is_locked "$LOG"; then echo "Project is open in the Unity editor: close it or use MCP for Unity run_tests."; exit 4; fi
grep -E "error CS[0-9]+" "$LOG" | sort -u | head -40
if [[ -f "$RESULTS" ]]; then
  grep -o '<test-run [^>]*>' "$RESULTS" | grep -oE '(result|total|passed|failed|skipped)="[^"]*"' | tr '\n' ' '; echo
  grep -B1 -A6 'result="Failed"' "$RESULTS" | grep -E '<test-case|<message' | sed 's/^ *//' | head -40
else
  echo "No results file. See $LOG"
fi
exit $code
