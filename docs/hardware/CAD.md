# CAD exports and hardware design files

This document specifies where CAD exports for the ZD550-class reference quadcopter live, which formats to commit, their licence, and how CAD files map to [BOM.md](BOM.md) and `data/parts/catalog.json`.

> **Status:** Draft. No CAD exports have been committed yet.

## Where CAD files live

All committed CAD exports belong under `docs/hardware/cad/` (create the directory when adding the first export):

```text
docs/hardware/
  BOM.md
  CAD.md
  cad/
    assembly/    # Full reference quadcopter assembly
    parts/       # Individual custom parts (mounts, plates, brackets) and COTS reference models
```

- **Authoring tool:** Team CAD is authored in Fusion 360 ([PROJECT_BRIEF.md](../PROJECT_BRIEF.md) §8). `TODO(human)` decide whether to also store native `.f3d` archives alongside neutral exports or keep `.f3d` in a linked release/storage.
- **Large files:** `TODO(human)` confirm repository file-size limits and whether Git LFS should be enabled before committing large assembly files.
- **Separation from Unity:** Keep engineering CAD exports in `docs/hardware/cad/` rather than inside `Assets/`. If a mesh is later imported into Unity for the hangar, place it under `Assets/_Project/Art/Models/` (team-authored) or `Assets/ThirdParty/` (third-party) and let Unity generate its `.meta` file ([AGENTS.md](../../AGENTS.md) §3).
- **Third-party models:** Every vendor or community 3D model committed here must have an open, redistributable licence and an entry in [ASSETS.md](../ASSETS.md). Closed-source or non-redistributable models are forbidden ([PROJECT_BRIEF.md](../PROJECT_BRIEF.md) §8).

## Export formats and conventions

| Format | Extension | Purpose | Notes |
|---|---|---|---|
| **STEP** | `.step` / `.stp` | Primary interchange format (exact solid/B-rep geometry) | Required for editing, re-export and CNC/machining. `TODO(human)` confirm AP214 vs AP242 profile. |
| **STL** | `.stl` | Triangulated mesh for 3D printing and quick preview | Binary STL, exported in millimetres. Required for 3D-printable custom parts and optional for COTS reference geometry. |

Conventions:

- **Units:** millimetres (mm).
- **Coordinate frame and origin:** `TODO(human)` specify the assembly origin and axis convention (e.g. forward axis and Z-up vs Y-up) so exports align cleanly with Gazebo/PX4 and Unity imports.
- **File naming:** use lowercase, hyphens and no spaces:
  - Cataloged parts: `<catalog-id>.<ext>` (for example `holybro-pixhawk-6c.step`).
  - Custom parts not in the catalog: `<part-slug>_r<rev>.<ext>` (for example, `lidar-l2-mount_r1.step`, `lidar-l2-mount_r1.stl`).

## Licence

Design files made by the team are licensed under the [CERN-OHL-P v2](../../LICENSES/CERN-OHL-P-2.0.txt) (SPDX: `CERN-OHL-P-2.0`), a permissive licence written for open hardware. [BOM.md](BOM.md#licence) has the notice. Models from makers or other people keep their own licence; they must allow redistribution and be listed in [ASSETS.md](../ASSETS.md).

## Mapping to catalog IDs

Every cataloged part's ID matches [`data/parts/catalog.json`](../../data/parts/catalog.json) and [BOM.md](BOM.md) verbatim.

| Part / assembly | Catalog ID | File(s) in `docs/hardware/cad/` | Format | Author / source | Licence | Status |
|---|---|---|---|---|---|---|
| Full assembly (ZD550-class) | `N/A` (assembly; `TODO(human)` if cataloged) | `TODO(human)` | STEP, STL | Team CAD (`TODO(human)`) | `TODO(human)` | Pending |
| Frame (ZD550-class) | `TODO(human)` | `TODO(human)` | STEP, STL | `TODO(human)` | `TODO(human)` | Pending |
| Brushless motor | `TODO(human)` | `TODO(human)` | STEP | `TODO(human)` | `TODO(human)` | Pending |
| ESC | `TODO(human)` | `TODO(human)` | STEP | `TODO(human)` | `TODO(human)` | Pending |
| Propeller | `TODO(human)` | `TODO(human)` | STEP, STL | `TODO(human)` | `TODO(human)` | Pending |
| Battery | `TODO(human)` | `TODO(human)` | STEP | `TODO(human)` | `TODO(human)` | Pending |
| Flight controller (Pixhawk) | `TODO(human)` | `TODO(human)` | STEP | `TODO(human)` | `TODO(human)` | Pending |
| LiDAR (Unitree L2, optional) | `TODO(human)` | `TODO(human)` | STEP | `TODO(human)` | `TODO(human)` | Pending |
| Companion computer (optional) | `TODO(human)` | `TODO(human)` | STEP | `TODO(human)` | `TODO(human)` | Pending |
| Custom mounts / brackets | `TODO(human)` | `TODO(human)` | STEP, STL | Team CAD (`TODO(human)`) | `TODO(human)` | Pending |

## Checklist for adding a CAD export

1. Export from Fusion 360 in millimetres as STEP (and binary STL for 3D-printable parts).
2. Place the file in `docs/hardware/cad/assembly/` or `docs/hardware/cad/parts/` using the naming convention above.
3. Verify the file contains no closed-source or non-redistributable geometry; if it is a third-party model, add an entry to [ASSETS.md](../ASSETS.md).
4. Update the mapping table above and the matching row in [BOM.md](BOM.md) with the filename, source, licence and **Catalog ID**.
