# AGENTS.md: working rules

**Before every task, read `docs/PROJECT_BRIEF.md`.** It holds the idea, scope and architecture; this file holds the rules. If the two disagree, or a task falls outside the brief's scope (section 8), stop and ask the human.

These rules apply to every agent in this repo: Claude Code, Codex, Antigravity, and any sub-agent they start.

## 1. Engine and packages

- Unity **6000.3.30f1** (6.3 LTS). The source of truth is `ProjectSettings/ProjectVersion.txt`. Never upgrade the editor or a package without an issue that says so.
- Render pipeline: URP (Universal 3D template). PC renderer: `Assets/Settings/PC_RPAsset.asset`.
- Packages: Input System, Cinemachine, ProBuilder, Test Framework, MCP for Unity (editor tooling only).
- UI: UI Toolkit (UXML/USS). Do not add uGUI canvases for new UI.
- Scripting backend: Mono. Target: Windows x64.

## 2. Folder layout

```
Assets/
  _Project/
    Scripts/
      Core/        FlyZone.Core        (shared types, IDroneTelemetry, events, utils)
      Drone/       FlyZone.Drone       (flight model, input, cameras)      owner: Dev A
      Hangar/      FlyZone.Hangar      (stands, turntable, camera blend)   owner: Dev B
      Missions/    FlyZone.Missions    (objectives, gates, scoring)        owner: Dev B
      UI/          FlyZone.UI          (cards, HUD, menus)                 owner: Dev B
      Editor/      FlyZone.EditorTools (editor-only builders, menu items)
      Tests/
        EditMode/  FlyZone.Tests.EditMode
        PlayMode/  FlyZone.Tests.PlayMode  (only when an issue asks for it)
    Prefabs/
    Scenes/        Bootstrap, Hangar, TrainingField, Gameplay; Sandbox/<name>.unity
    Data/          Parts/, Drone/, Missions/   (ScriptableObject assets)
    Art/           Models/, Materials/, Textures/, UI/ (UXML, USS, icons)
    Audio/
    Settings/
  ThirdParty/      every imported asset, one folder each, listed in docs/ASSETS.md
data/
  parts/           catalog.json + catalog.schema.json: the one parts catalog (web + Unity)
web/               Drone Builder (Vite + React + TypeScript)
  src/rules/       compatibility rules engine: pure functions, no React, no I/O
  src/ui/          React components
  netlify/functions/  assistant endpoint (server-side LLM call)
  worker/          the same functions on Cloudflare, without an API key (wrangler.jsonc)
docs/              brief, setup, assets register, CAD/BOM
```

- Namespaces mirror assemblies: `FlyZone.Drone`, `FlyZone.Hangar.Stands`, and so on.
- Hangar, Missions and UI must not reference `FlyZone.Drone`. They talk to the drone only through interfaces in `FlyZone.Core` (`IDroneTelemetry` and friends) and are built against a mock drone.
- Leave the template's `Assets/Settings/` where it is; new project settings assets go in `Assets/_Project/Settings/`.

## 3. Unity files: never edit by hand

- **Never edit `.unity`, `.prefab`, `.asset`, `.mat` or `.meta` files with a text editor or a script that writes YAML.** Not even "one small field".
- Scenes, prefabs and ScriptableObject assets are created by **editor scripts** in `Assets/_Project/Scripts/Editor/`, exposed as menu items under `FlyZone/…` (for example `FlyZone/Build/Hangar Scene`). Builders must be idempotent: running one twice gives the same result.
- If MCP for Unity is connected, you may use its scene/asset tools in the live editor instead, then save through Unity.
- Never create `.meta` files yourself. Let Unity import the asset, then commit the generated `.meta` together with the asset.
- Do not move or rename assets with `git mv` or `mv`; use the editor (or an editor script with `AssetDatabase.MoveAsset`) so GUIDs survive.
- Each scene has one owner (brief §9). Do not modify a scene you do not own; open an issue instead.

## 4. Code rules

- All flight tunables live in `DroneConfig` (ScriptableObject). No magic numbers in flight code. Defaults: ZD550-class, about 3.0 kg, hover near 60% throttle.
- Physics in `FixedUpdate`; input in `Update`/Input System callbacks.
- Pure logic (PID, motor lag, scoring, config maths) goes in plain C# classes with no `MonoBehaviour`, so EditMode tests can cover it.
- Every new behaviour gets an EditMode test in `FlyZone.Tests.EditMode`.
- No new third-party package or asset without an issue and a line in `docs/ASSETS.md` (name, source URL, licence, author). Closed-source or non-redistributable assets are forbidden.
- Never build anything listed as out of scope in brief §8.

## 4b. Web and data rules

- TypeScript `strict`. The rules engine (`web/src/rules/`) is pure: input is a build plus the catalog, output is a list of findings (`error` / `warning` / `info`, rule id, message, involved part ids) and derived numbers. No React, no fetch, no randomness. Every rule has Vitest tests, including a passing and a failing build.
- The rules engine is the source of truth. The AI assistant only explains findings and suggests catalog parts; it never decides compatibility, and the UI must work when the assistant is down.
- API keys and secrets never enter the repo, the client bundle or logs. The browser calls our serverless function; only the function calls the LLM provider. `.env` stays git-ignored; document variables in `web/.env.example`.
- Catalog data: never invent specs. Every part has a `source` (datasheet or shop URL). Unknown values are `null` with a `TODO(human)` note, not guesses. `data/parts/catalog.json` must validate against `catalog.schema.json` (a test enforces it).
- Accessibility: every drag-and-drop action has a click/keyboard alternative.

## 5. Git flow

1. Work starts from a GitHub issue with acceptance criteria.
2. Branch from an up-to-date `main`: `feat/<issue>-<slug>` (also `fix/…`, `chore/…`, `docs/…`, `test/…`). Example: `feat/12-angle-mode-pid`.
3. **One agent per branch.** Never commit to a branch another agent or person is working on. Never push to `main`.
4. Commits follow **Conventional Commits** with the area as scope:
   `feat(drone): add first-order motor lag`, `fix(hangar): clamp camera blend time`, `test(missions): cover gate ordering`, `docs: update ASSETS.md`, `chore(ci): …`.
   Types: `feat`, `fix`, `refactor`, `perf`, `test`, `docs`, `chore`, `build`, `ci`. Scopes: `core`, `drone`, `hangar`, `missions`, `ui`, `editor`, `tests`, `assets`, `ci`, `web`, `rules`, `assistant`, `data`, `docs`.
5. Open a PR into `main` whose body contains `Closes #N`, a summary, how it was tested, and a screenshot or GIF for visual changes. The PR title is a Conventional Commit line (it becomes the squash commit).
6. AI review (Codex) → a human play-tests → the human squash-merges. Agents never merge.
7. **Everybody can read this repository.** Commit with a GitHub `noreply` address. No names, school numbers or pictures of learners, no class codes, no keys and no private addresses in commits, issues, pull requests or pictures.

## 6. Checks and commands

The editor binary on Linux is `~/Unity/Hub/Editor/<version>/Editor/Unity`; the scripts below find it from `ProjectVersion.txt`.

| What | Command |
|---|---|
| EditMode tests | `tools/run-tests.sh` (results in `TestResults/editmode.xml`) |
| PlayMode tests | `tools/run-tests.sh PlayMode` |
| Compile check (editor closed) | `tools/compile-check.sh` |
| Compile check (editor open) | read the editor log: Linux `~/.config/unity3d/Editor.log`, Windows `%LOCALAPPDATA%\Unity\Editor\Editor.log`; or MCP for Unity `read_console` |
| Player build (editor closed) | `tools/build-player.sh` (Windows x64, into `Builds/`) or `tools/build-player.sh linux` |
| Merge driver (once per clone) | `tools/setup-git.sh` |
| Web: install / test / build | `cd web && npm ci && npm test && npm run build` |
| Web: type check / lint | `cd web && npm run typecheck && npm run lint` |
| Web: local dev | `cd web && npm run dev` |

Batch mode cannot open a project the editor already has open. If the editor is open, use MCP for Unity (`run_tests`, `read_console`, `refresh`) or ask the human to close it.

## 7. Definition of done

- The project compiles with no Console errors (`error CS…` none in the log). For `web/` changes: `npm run typecheck`, `npm run lint`, `npm test` and `npm run build` all pass.
- EditMode tests pass.
- The PR describes the change, with a screenshot or GIF for visual work.
- No `.unity` or `.prefab` file was edited by hand; scenes and prefabs come from editor scripts.
- New `.meta` files are committed after Unity imported them.
- New third-party assets are listed in `docs/ASSETS.md`.

## 8. Agents and hand-offs

| Agent | Role | How it is started |
|---|---|---|
| Claude Code | Implements issues (`/feature N`), runs checks | VS Code / terminal |
| Codex (GPT) | Reviews PRs; may implement a delegated issue | `codex exec review --base main`, or `/codex` from Claude |
| Antigravity (Gemini) | Takes separate issues on its own branch | Antigravity IDE, or `agy -p` via `/gemini` from Claude (headless mode needs a command allowlist, see `.claude/agy-settings.json`) |
| Image tools | Concept art, textures, icons | Human-driven; results go through `docs/ASSETS.md` |

- An issue is assigned to an agent with an `agent:*` label. Do not start work on an issue labelled for another agent.
- A delegated agent works in its own git worktree, outside this folder: `../energco-unicef-oyun-demo.worktrees/<branch>`.
- Reviewers report findings; they do not push to the branch they review.

## 9. Humans decide

Feel, visual quality, priorities, merges, anything touching real flights or regulation, new dependencies, and the open questions in brief §10. When unsure, ask instead of guessing. Nothing in this repo flies a real aircraft.
