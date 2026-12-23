#!/usr/bin/env bash
# Runs the in-game helper on this computer, without an account or a key: a small open model (Ollama) behind the same
# function that Netlify runs (web/netlify/functions/assistant.ts). The Unity editor finds it by itself; a player needs
# -assistant-url http://127.0.0.1:5173/api/assistant. The web Drone Builder runs at the same address. Ctrl+C stops it.
# Usage: tools/helper.sh [model]
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
MODEL="${1:-gemma4:e4b}"; PORT=5173; URL="http://127.0.0.1:11434"
export OLLAMA_HOST=127.0.0.1:11434 OLLAMA_NO_CLOUD=1
OLLAMA="$(command -v ollama || echo "$HOME/.local/opt/ollama/bin/ollama")"
[[ -x "$OLLAMA" ]] || { echo "Ollama is missing: docs/SETUP.md, \"In-game helper\"." >&2; exit 1; }

if ! curl -sf "$URL/api/version" >/dev/null; then
  mkdir -p "$ROOT/Logs"
  "$OLLAMA" serve >"$ROOT/Logs/ollama.log" 2>&1 &
  server=$!; trap 'kill $server 2>/dev/null' EXIT
  for _ in {1..60}; do curl -sf "$URL/api/version" >/dev/null && break; sleep 0.5; done
fi
"$OLLAMA" show "$MODEL" >/dev/null 2>&1 || "$OLLAMA" pull "$MODEL"
echo "Loading $MODEL…"
curl -sf "$URL/api/chat" -d "{\"model\":\"$MODEL\",\"messages\":[],\"keep_alive\":\"30m\",\"options\":{\"num_ctx\":8192}}" >/dev/null

cd "$ROOT/web"
[[ -d node_modules ]] || npm ci
echo "The helper answers at http://127.0.0.1:$PORT/api/assistant"
LLM_PROVIDER=ollama LLM_MODEL="$MODEL" LLM_URL="$URL" npx vite --host 127.0.0.1 --port $PORT --strictPort
