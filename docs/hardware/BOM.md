# Bill of materials: ZD550-class reference quadcopter

This document tracks the bill of materials (BOM) for the ZD550-class reference quadcopter used by FlyZone-TwinResQ (see [PROJECT_BRIEF.md](../PROJECT_BRIEF.md) §1, §6 and §10, and [CAD.md](CAD.md) for CAD exports).

> **Status:** Draft. Exact component models, individual masses and datasheet links are awaiting confirmation from the hardware team. Unknown entries are marked `TODO(human)` — no specifications are guessed or invented.

> **Catalog alignment:** `data/parts/catalog.json` does not exist yet. Once it is created, fill in the **Catalog ID** column so every shared part matches its exact ID in `data/parts/catalog.json`.

> **Safety boundary:** On the real aircraft, flight-critical control stays on the Pixhawk running PX4 ([PROJECT_BRIEF.md](../PROJECT_BRIEF.md) §3). Nothing in this repository flies a real aircraft.

## Aircraft-level reference values

| Property | Value | Source | Notes |
|---|---|---|---|
| Airframe class | ZD550-class (550 mm wheelbase quadcopter, X configuration) | [PROJECT_BRIEF.md](../PROJECT_BRIEF.md) §6; issue #24 | Exact frame kit/manufacturer `TODO(human)` |
| Total mass (approx.) | ~3.0 kg | [PROJECT_BRIEF.md](../PROJECT_BRIEF.md) §6; [AGENTS.md](../../AGENTS.md) §4 | `TODO(human)` confirm whether measured with or without optional Unitree L2 payload and companion computer |
| Hover throttle (approx.) | ~60 % | [PROJECT_BRIEF.md](../PROJECT_BRIEF.md) §6; [AGENTS.md](../../AGENTS.md) §4 | Reference tuning target for the simulator flight model |
| Flight controller firmware | PX4 on Pixhawk | [PROJECT_BRIEF.md](../PROJECT_BRIEF.md) §3 | Exact Pixhawk board revision and PX4 version `TODO(human)` |
| `BATT_CAPACITY` (FC parameter) | 3300 mAh | Real aircraft flight controller parameters (issue #24) | `TODO(human)` link/archive parameter file and confirm against physical battery label |
| `BATT_LOW_VOLT` (FC parameter) | 10.5 V | Real aircraft flight controller parameters (issue #24) | `TODO(human)` confirm cell count and whether threshold is total pack voltage or per-cell; do not infer chemistry/cell count without checking the pack |

## Core airframe and avionics

Every filled cell below has a source. All other fields must remain `TODO(human)` until verified from a datasheet, shop listing or measured hardware record.

| Part | Catalog ID | Model / specification | Qty | Mass (g) | Source | Design file licence | Notes |
|---|---|---|---|---|---|---|---|
| Frame | `TODO(human)` | ZD550-class (550 mm wheelbase, X configuration); exact manufacturer/kit `TODO(human)` | 1 | `TODO(human)` | [PROJECT_BRIEF.md](../PROJECT_BRIEF.md) §6; issue #24 (datasheet/URL `TODO(human)`) | `TODO(human)` (see [CAD.md](CAD.md)) | Confirm whether landing gear and PDB are included in kit |
| Brushless motors | `TODO(human)` | `TODO(human)` | 4 | `TODO(human)` | `TODO(human)` | `N/A — COTS` (`TODO(human)` for any CAD model) | Record KV rating, voltage rating and peak current for `catalog.json` |
| ESC | `TODO(human)` | `TODO(human)` | `TODO(human)` | `TODO(human)` | `TODO(human)` | `N/A — COTS` (`TODO(human)` for any CAD model) | Confirm qty (`4` individual vs `1` 4-in-1), continuous/burst current and voltage rating |
| Propellers | `TODO(human)` | `TODO(human)` | 4 (2 CW, 2 CCW) | `TODO(human)` | `TODO(human)` | `N/A — COTS` (`TODO(human)` for any CAD model) | Record diameter × pitch and material |
| Battery | `TODO(human)` | `TODO(human)` (FC params: `BATT_CAPACITY` 3300 mAh, `BATT_LOW_VOLT` 10.5 V) | 1 | `TODO(human)` | FC parameters (issue #24); pack datasheet/URL `TODO(human)` | `N/A — COTS` | Confirm qty, chemistry, cell count, C-rating and connector |
| Flight controller | `TODO(human)` | Pixhawk (exact revision `TODO(human)`), running PX4 | 1 | `TODO(human)` | [PROJECT_BRIEF.md](../PROJECT_BRIEF.md) §3; board datasheet/URL `TODO(human)` | `TODO(human)` | Confirm open-hardware revision and CAD licence |
| Power module / PDB | `TODO(human)` | `TODO(human)` | `TODO(human)` | `TODO(human)` | `TODO(human)` | `N/A — COTS` (`TODO(human)` for any CAD model) | Note if integrated into frame or flight controller kit |
| RC receiver | `TODO(human)` | `TODO(human)` | 1 | `TODO(human)` | `TODO(human)` | `N/A — COTS` (`TODO(human)` for any CAD model) | Required for manual RC override on real aircraft ([PROJECT_BRIEF.md](../PROJECT_BRIEF.md) §3) |
| GNSS / compass module | `TODO(human)` | `TODO(human)` | `TODO(human)` | `TODO(human)` | `TODO(human)` | `N/A — COTS` (`TODO(human)` for any CAD model) | — |
| Telemetry radio | `TODO(human)` | `TODO(human)` | `TODO(human)` | `TODO(human)` | `TODO(human)` | `N/A — COTS` (`TODO(human)` for any CAD model) | — |
| Landing gear | `TODO(human)` | `TODO(human)` | `TODO(human)` | `TODO(human)` | `TODO(human)` | `TODO(human)` | Mark as included in frame if not separate |
| Fasteners, wiring and vibration damping | `TODO(human)` | `TODO(human)` | `TODO(human)` | `TODO(human)` | `TODO(human)` | `TODO(human)` | Include battery strap, connectors and standoffs |

## Optional payloads and research avionics

| Part | Catalog ID | Model / specification | Qty | Mass (g) | Source | Design file licence | Notes |
|---|---|---|---|---|---|---|---|
| LiDAR (optional payload) | `TODO(human)` | Unitree L2 | 0 or 1 | `TODO(human)` | Issue #24 (research aircraft); https://www.unitree.com (exact L2 datasheet URL `TODO(human)`) | `N/A — COTS` (`TODO(human)` for mount CAD and any vendor model) | Used on the research aircraft; hangar inclusion is an open question ([PROJECT_BRIEF.md](../PROJECT_BRIEF.md) §10). Record sensor mass plus mount/cable mass. |
| Companion computer | `TODO(human)` | `TODO(human)` | 0 or 1 | `TODO(human)` | [PROJECT_BRIEF.md](../PROJECT_BRIEF.md) §3; datasheet/URL `TODO(human)` | `N/A — COTS` (`TODO(human)` for any CAD model) | Advisory AI/navigation only; never replaces RC override or failsafes |
| Camera / VTX | `TODO(human)` | `TODO(human)` | 0 or 1 | `TODO(human)` | `TODO(human)` | `N/A — COTS` (`TODO(human)` for any CAD model) | Optional Drone Builder slot ([PROJECT_BRIEF.md](../PROJECT_BRIEF.md) §2a) |
| Custom mounts / brackets | `TODO(human)` | `TODO(human)` | `TODO(human)` | `TODO(human)` | Team CAD in `docs/hardware/cad/` (`TODO(human)`) | `TODO(human)` (see [CAD.md](CAD.md)) | E.g. LiDAR mount, companion computer plate, antenna/GNSS mast |

## Mass rollup

| Item | Mass (g) | Status |
|---|---|---|
| Sum of core airframe and avionics | `TODO(human)` | Pending individual part masses |
| Sum of optional payloads fitted | `TODO(human)` | Pending individual part masses |
| **Measured all-up weight (AUW)** | ~3000 g (~3.0 kg) | Reference figure from [PROJECT_BRIEF.md](../PROJECT_BRIEF.md) §6; reconcile once weighed |

## Rules for updating this BOM

1. **No invented specs.** Only enter values backed by a datasheet, manufacturer/shop URL, flight-controller parameter file or direct measurement. Leave unknowns as `TODO(human)`.
2. **Match the parts catalog.** Once `data/parts/catalog.json` exists, update every **Catalog ID** so it matches the catalog entry verbatim, and ensure specs match across both files.
3. **Record third-party models.** Any vendor or community 3D model added for a part must be redistributable and logged in [ASSETS.md](../ASSETS.md) ([PROJECT_BRIEF.md](../PROJECT_BRIEF.md) §8).
4. **Keep masses consistent.** State per-unit mass and total mass when `Qty > 1` (e.g. `4 × X g = Y g`).
