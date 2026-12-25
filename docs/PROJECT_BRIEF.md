# FlyZone-TwinResQ: Project Brief

Read this before any task. `AGENTS.md` holds the working rules; this file holds the idea. When the two disagree, ask the human instead of guessing.

## 1. What we are building

FlyZone-TwinResQ is an open-source platform that teaches young people to simulate, build and safely operate drones for disaster response. It also develops an open, reproducible drone that can support responders where satellite positioning (GNSS) is degraded or unavailable.

This repository has three goals, in this order:

1. **The EOI prototype (now, 2 weeks).** A working early prototype and public proof points for the UNICEF Venture Fund expression of interest (EOI): a web **Drone Builder** with a compatibility rules engine and an AI assistant, live on the web, plus CAD/BOM documentation for the reference quadcopter (section 2a).
2. **The demo (next).** A short Unity demo (about 3 minutes) that proves the team can build the training simulator.
3. **The platform (later).** The Unity learner app grows into Tier A1 of the full system described in the project proposal, prepared for the UNICEF Venture Fund.

Everything we build is released under open licences: code under MIT, content and data under CC BY 4.0, hardware documents under CERN-OHL-P-2.0 (`README.md`, Licences). Build nothing that cannot be open-sourced.

## 2a. The EOI prototype: Drone Builder (web)

A browser app evaluators can open from a link, with no install:

1. **Catalog.** A list of real drone parts grouped by slot: frame, motors, ESC, propellers, battery, flight controller (camera/VTX and receiver optional).
2. **Build.** The learner drags parts from the catalog into the build slots (click-to-add works too, for keyboard and touch users).
3. **Compatibility rules engine.** As soon as a slot changes, deterministic rules check the build and show errors and warnings live: battery cell count vs motor and ESC voltage rating, ESC current vs motor peak current, propeller size vs frame limit, thrust-to-weight ratio, estimated hover throttle and flight time. The rules engine is the source of truth.
4. **AI assistant.** An LLM explains the rule results in plain language and suggests fixes. It is advisory only: it receives the build and the rule results, never overrides them, and the builder still works when the assistant is unavailable.

All part data lives in one catalog file (section 5) that the Unity hangar will reuse later, so the web builder and the simulator agree.

## 2. The demo: Hangar → Flight

The game opens with a start screen in front of the garage (build, fly now, settings, quit) in Turkish, English or Arabic. After it comes one continuous flow, with no avatar and no shopkeeper:

1. **Hangar: learn the parts.** The learner stands in a garage workshop: a workbench with, behind it, labelled shelves that hold every part of the catalog at real size (human decision, 2026-12-20, issue #143; before that, a hangar with part stands). Clicking a shelf moves the camera smoothly to it (Cinemachine blend) and an info card slides in; a part under the pointer comes closer and turns.
2. **Assembly bench: build your own drone.** The drone sits on the workbench in front of the shelves. The learner picks a part for each slot (click, with a keyboard alternative), it is carried to the bench, and the learner mounts it step by step. The compatibility checks give the same results as the web rules engine. The finished build sets the drone's mass, thrust and battery in `DroneConfig`, so the build changes how the drone flies. This link is the demo's strongest moment: protect it.
3. **Pre-flight check.** 3–4 clicks: propeller direction, battery, arm.
4. **Mission.** Takeoff, hover, a few gates, landing, then a score screen. A second mission, search and rescue (human decision 2026-12-20, #128), is chosen after "Fly now" on the start screen or at the bench: find three missing people (training mannequins, outdoors) with the drone's camera, then land. After a completed mission the motors stay off until the learner flies again (human decision 2026-12-25).

Hangar parts: frame, motor, ESC, flight controller, propeller, battery, camera/VTX, receiver, plus four mission parts: companion computer, GNSS/GPS module, gimbal camera and LiDAR (Unitree L2). Each card shows the part's name, what it does, 3–5 key specs, and its effect on flight (if any). The mission parts are optional slots: in the game they add mass and power draw.

The optional in-game helper uses buttons only and needs internet.

**Drone model.** The drone is built by an editor script at the real dimensions of the reference parts. Each dimension cites its datasheet, or is marked `TODO(human)` until it is measured. The model has a socket for every part the bench can mount. Team CAD exports replace the code-built parts when they exist.

## 3. Architecture

| Tier | What | Status |
|---|---|---|
| W Drone Builder (web) | Browser app: part catalog, drag-and-drop builder, compatibility rules engine, AI assistant. Needs internet only for the assistant. | This repo (`web/`), now (EOI) |
| A1 Learner app | Unity desktop app: hangar, assembly, basic flight, scenarios, scoring. Own flight model. Runs offline on Windows laptops; only the optional in-game helper, the class sign-in and the survey (section 8) need internet. | This repo, now |
| A2 Engineering sim | PX4 SITL + Gazebo Harmonic + QGroundControl with the tuned ZD550-class model. Advanced missions and GNSS-loss scenarios. | Separate workspace |
| B Digital twin | Unity renders and simulates; PX4 SITL is the flight controller via its simulator MAVLink interface. | Phase 4, not now |

**Safety boundary (real aircraft):** flight-critical control stays on the Pixhawk (PX4). AI and navigation code on the companion computer may advise but never replaces RC override or failsafes. Nothing in this repo flies a real aircraft.

## 4. Tech stack

- Unity 6.3 LTS (exact patch in `ProjectSettings/ProjectVersion.txt`), URP, Universal 3D template.
- Packages: Input System (gamepad + USB RC transmitter as HID joystick), Cinemachine, ProBuilder, Test Framework.
- UI: UI Toolkit (UXML/USS) for cards, HUD and menus.
- Scripting backend for demo builds: Mono (either developer can build Windows from Linux or Windows).
- Target: Windows x64 laptop; developed on Ubuntu 24.04 and Windows.
- Web Drone Builder: Vite + React + TypeScript, tests with Vitest. Hosted on Netlify (static site plus serverless functions for the assistant and the class). The same site and functions also run as one Cloudflare Worker, where the model answers inside the account and no key exists; the game uses that one. The LLM provider is chosen by an environment variable; API keys live only in the hosting environment, never in the repo or the browser.

## 5. Code and data design

Folders: `Assets/_Project/{Scripts, Prefabs, Scenes, Data, Art, Audio, Settings}`; third-party imports go in `Assets/ThirdParty/`. The web builder lives in `web/`. The shared parts catalog lives in `data/parts/catalog.json` (validated by a JSON schema next to it): the web builder reads it directly, and the Unity `PartDefinition` assets will be generated from it. The assembly bench uses a C# port of the rules engine; shared JSON fixtures (a build plus its expected findings) keep the two engines in agreement.

Assemblies: Core, Drone, Hangar, Missions, UI, Tests. Missions, UI and Hangar talk to the drone only through interfaces.

Data assets (ScriptableObjects):

- **PartDefinition**: name, description, specs list, prefab, camera distance/angle, flight effect (mass delta, thrust delta), physical dimensions and the model socket it mounts on.
- **DroneConfig**: total mass, arm length, motor max thrust, motor time constant, drag, PID gains, rates.
- **MissionDefinition**: objectives, gates/checkpoints, time limit, scoring weights.

Contract between the drone and everything else:

```csharp
public interface IDroneTelemetry
{
    Vector3 Position { get; }
    Vector3 Velocity { get; }
    Quaternion Attitude { get; }
    float AltitudeAgl { get; }
    bool OnGround { get; }
    event System.Action Crashed;
    event System.Action Landed;
}
```

Hangar, missions and HUD are built against a mock drone that implements this interface, so they never wait on the flight model.

Scenes: Bootstrap, Hangar, TrainingField (environment), Gameplay (drone, cameras, mission manager, HUD). Environment and gameplay load additively. Personal test scenes go in `Scenes/Sandbox/<name>.unity`.

## 6. Flight model (Tier A1)

- Rigidbody quadcopter with per-motor thrust at the four arm positions, yaw from rotor torque, linear and angular drag.
- Motor lag: first-order response with time constant from `DroneConfig`.
- Angle (self-level) mode: cascaded PID (attitude → rate). Acro mode later.
- Altitude hold and wind/turbulence disturbance come in Phase 2.
- Reference aircraft: ZD550-class quad, about 3.0 kg, hover near 60% throttle. Use these as defaults so the feel matches the real aircraft and the Gazebo model.
- All tunables live in `DroneConfig`, never hard-coded, so they can be tuned in Play mode and reviewed in PR diffs.

## 7. Demo roadmap (about 6 weeks, relative)

| Phase | Developer A: flight | Developer B: hangar & content | Gate |
|---|---|---|---|
| EOI sprint (2 weeks, now) | Rules engine, assistant function | Catalog data, builder UI, CAD/BOM docs, README | Live web builder; public-ready repo |
| Setup (2–3 days) | Ruleset, mergetool | Board, templates | Project opens on both machines |
| Phase 1 (weeks 1–2) | Thrust model, angle-mode PID, gamepad + RC input, FPV/chase cameras | Hangar greybox, camera blend + info card, PartDefinition data, mission skeleton | Flight-ready: stable hover with the RC transmitter, flies through gates |
| Phase 1b (after first flight) | Realistic drone model at real dimensions, with sockets | Catalog: companion computer, GNSS, gimbal camera, LiDAR | The model and catalog are ready for the bench |
| Phase 2 (weeks 3–4) | Acro mode, wind, crash/landing detection, tuning; controls and flight-feel pass | Hangar models and lighting, assembly bench (build → `DroneConfig`), takeoff-gate-landing mission, scoring | Content complete: hangar → bench → flight plays end to end |
| Phase 3 (weeks 5–6) | Performance on the target PC, control settings menu | Main menu, audio, visual polish | Demo ready: v1.0-demo build runs cleanly on the target PC |

The Unity phases start after the EOI sprint. No new features in Phase 3.

## 8. Scope rules

In scope: everything in sections 2–7.

Out of scope for the demo (do not build, even if it seems easy):

- avatar or shopkeeper characters;
- VR/WebXR;
- a free-form AI tutor or chat in the Unity app. In scope instead (#203): an optional in-game helper behind buttons only (no typing), on the bench, the part card and the quiz. Like the web builder's assistant (section 2a) it is advisory, grounded in rule results, shows parts only under their game names, goes through the same serverless function (no key in the game), and the game works the same without it. For a class (#213) the game may ask who plays, on one card that can be skipped: name with the first letter of the surname, school number, class code. No account and no password. It gives each learner a daily share of questions; name and number never reach the AI provider, and are deleted after 30 days. Human decision 2026-12-25: learners register on the website (`/kayit`) and sign in inside the game; both put them on the class's list on our server. The game has a short survey (buttons only, sent without a name), and teacher and team see both on the class panel of the website (`/panel`);
- audio detection;
- multiplayer;
- PX4 coupling (that is Tier B);
- flight inside collapsed structures;
- anything that needs a closed-source asset we cannot redistribute.

Assets: drone parts must be accurate (team CAD exports from Fusion 360, real-part models with a compatible licence, or code-built models at datasheet dimensions until CAD exists). AI-generated 3D is allowed only for background props, decals and textures. Keep one visual style. Record every third-party asset and its licence in `docs/ASSETS.md`.

## 9. How we work

- **People:** two developers. A owns flight (Drone assembly), B owns hangar and content (Hangar, Missions, UI). Each scene has one owner.
- **Agents:**
  - Claude Code implements issues.
  - Codex reviews PRs.
  - Antigravity takes separate issues on its own branch.
  - Gemini/ChatGPT image tools make concept art, textures and icons.
- **Flow:** GitHub issue with acceptance criteria → branch `feat/<issue>-<slug>` → code + EditMode test → PR with `Closes #N` → AI review → a human play-tests → squash merge.
- **Humans decide:** feel, visual quality, priorities, merges, anything touching real flights or regulation.

Definition of done for any task:

- The project compiles with no Console errors.
- EditMode tests pass.
- The change is described in the PR, with a screenshot or GIF for visual work.
- No `.unity` or `.prefab` file was edited by hand; scenes and prefabs come from editor scripts.
- New `.meta` files are committed after Unity has imported them.

## 10. Open questions (ask, don't assume)

- Exact demo date and the target PC's specs.
- Whether a scanning LiDAR will be added to the real aircraft. The game includes a LiDAR (Unitree L2) as a learning part; that decision says nothing about the real aircraft.
- Which companion computer, GNSS module and gimbal camera the team uses (the catalog lists candidates until then).
- Final names and owners for developer roles A and B.
- The exact bill of materials of the reference ZD550-class aircraft (motor, ESC, propeller, battery models).
- LLM provider, account and monthly budget for the assistant (the web builder and the in-game helper share it), and the deployed address the game uses.
- Permission of the school and the parents for storing names and school numbers (#213), and which rules apply to it (KVKK). Until that is settled, leave `CLASS_CODE` empty on the live site.
- When the repository becomes public.
