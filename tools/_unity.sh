# Sourced by tools/*.sh. Sets ROOT and UNITY (editor binary). Override with UNITY_EDITOR=/path/to/Unity.
ROOT=$(git rev-parse --show-toplevel)
VER=$(sed -n 's/^m_EditorVersion: //p' "$ROOT/ProjectSettings/ProjectVersion.txt")
if [[ -n "${UNITY_EDITOR:-}" ]]; then UNITY="$UNITY_EDITOR"
elif [[ -x "$HOME/Unity/Hub/Editor/$VER/Editor/Unity" ]]; then UNITY="$HOME/Unity/Hub/Editor/$VER/Editor/Unity"
elif [[ -x "/c/Program Files/Unity/Hub/Editor/$VER/Editor/Unity.exe" ]]; then UNITY="/c/Program Files/Unity/Hub/Editor/$VER/Editor/Unity.exe"
else echo "Unity $VER not found. Set UNITY_EDITOR=/path/to/Unity" >&2; exit 3; fi
mkdir -p "$ROOT/Logs" "$ROOT/TestResults"
is_locked() { grep -qiE "another Unity instance is running|Multiple Unity instances cannot open the same project" "$1" 2>/dev/null; }
