# FlyZone-TwinResQ

FlyZone-TwinResQ is an open-source platform that teaches young people to simulate, build, and safely operate drones for disaster response. It also develops an open, reproducible quadcopter intended to support responders where satellite positioning (GNSS) is degraded or unavailable. Everything created for the project is released under open licences. This repository contains the early prototype and documentation being prepared for the UNICEF Venture Fund expression of interest (EOI), alongside the learner training simulator.

**Play the game (Windows 10 or 11):** [download FlyZone-TwinResQ.exe](https://github.com/GorkemLale/FlyZone-TwinResQ/releases/latest/download/FlyZone-TwinResQ.exe) and double-click it. No installation, no internet. While this repository is private, the link works only for people signed in to GitHub with access to it. What changed: [latest release](https://github.com/GorkemLale/FlyZone-TwinResQ/releases/latest).

**Live demo (web Drone Builder):** `TODO(human): live demo URL`

## What is in this repository

- **Web Drone Builder (`web/`, in progress):** A browser app (Vite, React, TypeScript, tested with Vitest) for exploring real drone parts and assembling a build with drag-and-drop or click/keyboard controls. A deterministic rules engine checks compatibility (voltage ratings, ESC current vs motor peak current, propeller clearance, thrust-to-weight ratio, and estimated hover throttle and flight time). An optional AI assistant runs behind a serverless function to explain rule findings in plain language; it never overrides the rules engine, and the builder works when the assistant is unavailable.
- **Shared parts catalog (`data/parts/`, in progress):** A single JSON catalog (`data/parts/catalog.json`) validated by a JSON schema, used by the web builder and planned for reuse by the Unity simulator.
- **Unity learner simulator (`Assets/`, `ProjectSettings/`, in progress):** A Unity 6.3 LTS (URP) desktop project bootstrapped for Tier A1 (hangar inspection, part configuration linked to flight behaviour, pre-flight check, and a basic mission). Unity feature development follows the EOI sprint.
- **Documentation (`docs/`):**
  - [Project brief](docs/PROJECT_BRIEF.md) — goals, architecture, flight model design, scope rules, and roadmap.
  - [Developer setup](docs/SETUP.md) — Unity Hub, Git merge driver, and tooling setup.
  - [Third-party assets register](docs/ASSETS.md) — every imported asset or package and its licence.
- **Helper scripts (`tools/`):** Shell scripts for configuring the Unity merge driver ([`tools/setup-git.sh`](tools/setup-git.sh)), running headless compile checks ([`tools/compile-check.sh`](tools/compile-check.sh)), running tests ([`tools/run-tests.sh`](tools/run-tests.sh)), and running the in-game helper with a model on this computer ([`tools/helper.sh`](tools/helper.sh)).

## Architecture

| Tier | What | Status |
|---|---|---|
| **W** — Drone Builder (web) | Browser app: part catalog, drag-and-drop builder, compatibility rules engine, and advisory AI assistant. Needs internet only for the assistant. | This repo (`web/`), in progress (EOI sprint) |
| **A1** — Learner app | Unity desktop app: hangar, assembly, basic flight, scenarios, and scoring. Own flight model. Runs offline on Windows laptops. | This repo, in progress |
| **A2** — Engineering sim | PX4 SITL, Gazebo Harmonic, and QGroundControl with the tuned ZD550-class model for advanced missions and GNSS-loss scenarios. | Separate workspace |
| **B** — Digital twin | Unity renders and simulates; PX4 SITL acts as the flight controller via its simulator MAVLink interface. | Phase 4, not yet started |

## Safety boundary

**Nothing in this repository flies a real aircraft.**

For the real-aircraft architecture described in the project brief, flight-critical control stays on the Pixhawk running PX4. AI and navigation code on a companion computer may advise, but never replaces RC override or failsafes.

## Quick start

### Web Drone Builder (`web/`)

Requires Node.js and npm. (Available once the `web/` scaffold is merged.)

```bash
cd web
npm ci
npm run dev
```

To run checks and build:

```bash
cd web
npm run typecheck
npm run lint
npm test
npm run build
```

The AI assistant is optional and calls an LLM provider from a Netlify serverless function. Environment variables are documented in `web/.env.example`. API keys must never be committed or exposed to the browser; `.env` is git-ignored.

### Unity simulator (Tier A1)

Developed on Ubuntu 24.04 and Windows, targeting Windows x64 (Mono scripting backend).

1. Install Unity Hub and Unity **6000.3.30f1** (6.3 LTS — see [`ProjectSettings/ProjectVersion.txt`](ProjectSettings/ProjectVersion.txt)) with the **Windows Build Support (Mono)** module.
2. Clone the repository and register the UnityYAMLMerge driver once (use Git Bash on Windows):
   ```bash
   tools/setup-git.sh
   ```
3. Open the repository folder in Unity Hub and wait for the initial import to finish.
4. With the editor closed, verify compilation and EditMode tests:
   ```bash
   tools/compile-check.sh
   tools/run-tests.sh
   ```

See [docs/SETUP.md](docs/SETUP.md) for full instructions, including optional MCP for Unity setup.

## Status and roadmap

The repository is in its **EOI sprint** (a 2-week sprint focused on the live web Drone Builder, CAD/BOM documentation for the reference ZD550-class quadcopter, and a public-ready repository).

Planned relative milestones (from [docs/PROJECT_BRIEF.md](docs/PROJECT_BRIEF.md)):

1. **EOI sprint (2 weeks, current):** Rules engine, assistant function, parts catalog, builder UI, CAD/BOM documentation, and README/licence.
2. **Setup (2–3 days):** Repository ruleset, merge driver, board, and templates so the project opens cleanly on all developer machines.
3. **Phase 1 (weeks 1–2):** Unity thrust model, angle-mode PID, gamepad and RC input, cameras, hangar greybox, info cards, part data, and mission skeleton.
4. **Phase 2 (weeks 3–4):** Acro mode, wind, crash/landing detection, hangar models and lighting, part choice affecting flight, takeoff–gate–landing mission, and scoring.
5. **Phase 3 (weeks 5–6):** Performance on the target PC, control settings menu, main menu, audio, visual polish, and demo build (`v1.0-demo`). No new features.

Unity phases start after the EOI sprint.

## How we work

Working rules, folder layout, coding standards, Git flow, and definition of done are documented in [AGENTS.md](AGENTS.md). Key points:

- Work starts from a GitHub issue with acceptance criteria, on a dedicated branch (`feat/<issue>-<slug>`, `fix/…`, `docs/…`, etc.) using Conventional Commits.
- Unity scenes, prefabs, and assets are never edited by hand; they are generated by idempotent editor scripts under `Assets/_Project/Scripts/Editor/` or saved through the Unity editor.
- Pure logic (flight maths, scoring, web compatibility rules) is covered by automated tests (EditMode tests in Unity, Vitest in `web/`).
- Pull requests are reviewed and must be tested and merged by a human.

## Licence

Released under the [MIT License](LICENSE). Third-party packages and assets are listed with their respective licences in [docs/ASSETS.md](docs/ASSETS.md).
