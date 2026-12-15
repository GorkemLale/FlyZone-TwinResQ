---
description: Read the Unity editor log, find compile errors and fix them until the project compiles
argument-hint: "[max-iterations, default 5]"
---

Get the project to compile with zero `error CS` lines. Max iterations: `$ARGUMENTS` (default 5).

1. **Find the right log.**
   - Editor open? (`pgrep -f "Unity.*-projectPath.*$(basename "$PWD")"` or ask MCP for Unity.) Then read the live editor log:
     Linux `~/.config/unity3d/Editor.log`, Windows `%LOCALAPPDATA%\Unity\Editor\Editor.log`. Use only the part after the last `Starting compilation` / `CompileScripts` / `Reloading assemblies` marker so you do not chase stale errors. If MCP for Unity is connected, prefer `read_console` (errors only) after triggering a refresh.
   - Editor closed? Run `tools/compile-check.sh`; it compiles in batch mode and prints errors (log: `Logs/compile.log`).
2. **Parse** every unique `Assets/...cs(line,col): error CSxxxx: message`. Group by file. Ignore warnings unless they are new in this branch and trivial.
3. **Fix the root cause**, not the symptom: missing `using`, wrong assembly reference in an `.asmdef` (asmdefs are JSON and may be edited), API changes in Unity 6.3, typos. Never fix by deleting tests, commenting out code, or weakening assembly boundaries (Hangar/Missions/UI must not reference `FlyZone.Drone`). If the fix needs a design choice, stop and ask.
4. **Recompile** (refresh via MCP, or rerun `tools/compile-check.sh`) and repeat until clean or the iteration limit is hit.
5. Report: errors found, what you changed (file:line), and the final state. If errors remain, list them with your best diagnosis.
