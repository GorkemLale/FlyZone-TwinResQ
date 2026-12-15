# Developer setup

For the two developers (Ubuntu 24.04 or Windows). Rules for working in the repo are in `AGENTS.md`.

1. Install Unity Hub and editor **6000.3.30f1** (see `ProjectSettings/ProjectVersion.txt`) with the Windows Build Support (Mono) module.
2. Clone the repo, then once: `tools/setup-git.sh` (registers UnityYAMLMerge for scenes and prefabs; on Windows run it from Git Bash).
3. Open the project from Unity Hub. The first import takes several minutes.
4. MCP for Unity (lets Claude Code and Codex drive the open editor):
   - Install `uv` (https://docs.astral.sh/uv/) so the Python server can start.
   - In Unity: `Window → MCP for Unity`, start the server (HTTP, default `http://localhost:8080/mcp`), then `Configure All Detected Clients` (Claude Code, Codex).
   - Restart Claude Code; `/mcp` should list the Unity server.
5. Check everything works: `tools/compile-check.sh` (editor closed) and `tools/run-tests.sh`.

Agents: Claude Code (`claude`), Codex (`npm i -g @openai/codex`, then `codex login`), Antigravity (`agy login`). GitHub CLI: `gh auth login`.
