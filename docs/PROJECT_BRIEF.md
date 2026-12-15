# FlyZone-TwinResQ: Project Brief

Read this before any task. `AGENTS.md` holds the working rules; this file holds the idea. When the two disagree, ask the human instead of guessing.

## 1. What we are building

FlyZone-TwinResQ is an open-source platform that teaches young people to simulate, build and safely operate drones for disaster response. It also develops an open, reproducible drone that can support responders where satellite positioning (GNSS) is degraded or unavailable.

This repository has two goals, in this order:

1. **The demo (now).** A short Unity demo (about 3 minutes) that proves the team can build the training simulator.
2. **The platform (later).** The Unity learner app grows into Tier A1 of the full system described in the project proposal, prepared for the UNICEF Venture Fund.

Everything we build is released under open licences. Build nothing that cannot be open-sourced.

## 2. The demo: Hangar → Flight

One continuous flow, with no avatar and no shopkeeper:

1. **Hangar.** The learner stands in a drone hangar with 6–8 part stands. Clicking a stand moves the camera smoothly to it (Cinemachine blend), the part rotates on a turntable, and an info card slides in.
2. **Configuration.** Some cards offer choices (battery, propellers). A choice changes the drone's mass and thrust in `DroneConfig`, so the configuration changes how the drone flies. This link is the demo's strongest moment: protect it.
3. **Pre-flight check.** 3–4 clicks: propeller direction, battery, arm.
4. **Mission.** Takeoff, hover, a few gates, landing, then a score screen.

Hangar parts: frame, motor, ESC, flight controller, propeller, battery, camera/VTX, receiver. Each card shows the part's name, what it does, 3–5 key specs, and its effect on flight (if any).

## 3. Architecture

| Tier | What | Status |
|---|---|---|
| A1 Learner app | Unity desktop app: hangar, assembly, basic flight, scenarios, scoring. Own flight model. Runs offline on Windows laptops. | This repo, now |
| A2 Engineering sim | PX4 SITL + Gazebo Harmonic + QGroundControl with the tuned ZD550-class model. Advanced missions and GNSS-loss scenarios. | Separate workspace |
| B Digital twin | Unity renders and simulates; PX4 SITL is the flight controller via its simulator MAVLink interface. | Phase 4, not now |

**Safety boundary (real aircraft):** flight-critical control stays on the Pixhawk (PX4). AI and navigation code on the companion computer may advise but never replaces RC override or failsafes. Nothing in this repo flies a real aircraft.

## 4. Tech stack

- Unity 6.3 LTS (exact patch in `ProjectSettings/ProjectVersion.txt`), URP, Universal 3D template.
- Packages: Input System (gamepad + USB RC transmitter as HID joystick), Cinemachine, ProBuilder, Test Framework.
- UI: UI Toolkit (UXML/USS) for cards, HUD and menus.
- Scripting backend for demo builds: Mono (either developer can build Windows from Linux or Windows).
- Target: Windows x64 laptop; developed on Ubuntu 24.04 and Windows.

## 5. Code and data design

Folders: `Assets/_Project/{Scripts, Prefabs, Scenes, Data, Art, Audio, Settings}`; third-party imports go in `Assets/ThirdParty/`.

Assemblies: Core, Drone, Hangar, Missions, UI, Tests. Missions, UI and Hangar talk to the drone only through interfaces.

Data assets (ScriptableObjects):

- **PartDefinition**: name, description, specs list, prefab, camera distance/angle, flight effect (mass delta, thrust delta).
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
| Setup (2–3 days) | Ruleset, mergetool | Board, templates | Project opens on both machines |
| Phase 1 (weeks 1–2) | Thrust model, angle-mode PID, gamepad + RC input, FPV/chase cameras | Hangar greybox, camera blend + info card, PartDefinition data, mission skeleton | Flight-ready: stable hover with the RC transmitter, flies through gates |
| Phase 2 (weeks 3–4) | Acro mode, wind, crash/landing detection, tuning | Hangar models and lighting, part choice → flight, takeoff-gate-landing mission, scoring | Content complete: hangar → flight plays end to end |
| Phase 3 (weeks 5–6) | Performance on the target PC, control settings menu | Main menu, audio, visual polish | Demo ready: v1.0-demo build runs cleanly on the target PC |

No new features in Phase 3.

## 8. Scope rules

In scope: everything in sections 2–7.

Out of scope for the demo (do not build, even if it seems easy):

- avatar or shopkeeper characters;
- VR/WebXR;
- an AI tutor;
- audio detection;
- multiplayer;
- PX4 coupling (that is Tier B);
- flight inside collapsed structures;
- anything that needs a closed-source asset we cannot redistribute.

Assets: drone parts must be accurate (team CAD exports from Fusion 360, or real-part models with a compatible licence). AI-generated 3D is allowed only for background props, decals and textures. Keep one visual style. Record every third-party asset and its licence in `docs/ASSETS.md`.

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
- Whether a scanning LiDAR will be added to the real aircraft (affects future hangar parts).
- Final names and owners for developer roles A and B.
