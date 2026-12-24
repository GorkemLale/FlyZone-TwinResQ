# FlyZone-TwinResQ Parts Catalog

`catalog.json` is the single shared catalog of real, purchasable drone parts used by both the web Drone Builder (`web/`) and the workshop of the game. Its structure is enforced by `catalog.schema.json` and mirrored in `web/src/domain/types.ts`.

The catalog covers six required slots (`frame`, `motor`, `esc`, `propeller`, `battery`, `flightController`), three optional flight slots (`powerBoard`, `camera`, `receiver`) and four optional mission slots (`companionComputer`, `gnss`, `gimbalCamera`, `lidar`), plus `referenceBuilds`. Most parts target a coherent 450–650 mm multirotor class (matching the ~3 kg ZD550-class PX4 reference aircraft), with a handful of parts from other classes (such as a 5-inch FPV frame, a 6S-only motor, a 15 A ESC, oversized 16-inch propellers, and PWM-only / DShot-only flight controllers) so the compatibility rules engine can be tested against real mismatches.

## Sourcing rule: every value must be on the source page

- **Never invent specs.** Every numeric value and protocol/firmware entry on a part must appear on the URL in that part's `source` field (manufacturer datasheet or major shop page).
- **Unknown values are `null`.** If the source page does not state a value, set it to `null` and explain why in `notes` (with a `TODO(human)` marker when human verification or measurement is needed). Never estimate silently.
- **Document unit conversions.** Units are grams (`massG`, `maxThrustG`), millimetres (`wheelbaseMm`), inches (`maxPropIn`, `diameterIn`, `pitchIn`, `propIn`), amps (`maxCurrentA`, `currentA`, `hoverCurrentA`, `continuousCurrentA`, `burstCurrentA`, `leadCurrentA`, `leadBurstCurrentA`), and mAh (`capacityMah`). If a source reports ounces or another unit, convert explicitly and record the original value in `notes`.
- **Single-unit mass.** `massG` is the mass of **one** unit. Quadcopter quantities (4 motors, 4 propellers, 4 single ESCs vs 1 4-in-1 ESC) are applied by the consumer.

## Mission parts and dimensions

- **Mission slots** (`companionComputer`, `gnss`, `gimbalCamera`, `lidar`) need `specs.powerW`: the power drawn from the flight battery in watts. Use the datasheet's typical or average value; if the page gives only a maximum or a supply rating, use that and say so in `notes`. The rules engine only adds a mission part's mass and power draw (power lowers the flight-time estimate); it runs no compatibility checks on them.
- **Candidates.** Until the team confirms its products, the companion computer and GNSS parts are candidates marked `TODO(human)`. The LiDAR (Unitree L2) was chosen for the game on 2026-12-18; it says nothing about the real aircraft.
- **`dimensionsMm`** (`lengthMm`, `widthMm`, `heightMm`) is the outer size of one unit, used by the Unity 3D model. A round part gives its diameter as length and width. If the dimensions come from another page than `source`, put that page in `dimensionsSource`. Every mission part has `dimensionsMm` (with `null` values plus `TODO(human)` when the source does not state them).

## How to add a part

1. Find an official manufacturer page, datasheet, or major shop page for a real, purchasable product.
2. Check the required fields and enums in `catalog.schema.json` for the target `slot`.
3. Choose a unique, lowercase kebab-case `id` in `manufacturer-model` form (for example `tmotor-mn3508-kv380`).
4. Copy specs strictly from the chosen `source` URL. Use `null` plus a `notes` explanation for any missing field.
5. For motors, note the exact test voltage and propeller row from the manufacturer's thrust table used for `maxThrustG` and `hoverCurrentA`, and copy every 100% row of the table into `fullThrottle` (`null` when the maker publishes none). `maxCurrentA` is something else: the motor's own limit (see below).
6. Validate the catalog by running `npm test` inside `web/`.

## Which current counts

Three numbers are easy to mix up. The rules use them like this:

- **What a motor draws** depends on the battery and the propeller. `fullThrottle` holds the maker's thrust table at 100% throttle, one row per battery (`cells`) and propeller (`propIn`); `maxThrustG` is one of these rows. The rules take the lowest row with at least as many cells and as big a propeller as the build. On fewer cells than were measured the motor draws less, at least in proportion to the voltage, so the row is scaled down by the cells.
- **What a motor survives** is `maxCurrentA`, its thermal limit ("max continuous current, 180 s"), which is higher. The rules count on it only when nothing was measured, or when the propeller is bigger than any the maker tested on such a battery; that also gives the warning `motor-propeller`.
- **An ESC** carries one motor and is judged by its `continuousCurrentA`, with 20% to spare. Its burst figure lasts for seconds only and does not count.
- **A power board** carries all four motors and is judged by its `burstCurrentA` (Holybro: under 60 s), with 20% to spare: full throttle lasts seconds, a hover draws far less. The lead and plug it comes with are judged by `leadBurstCurrentA`. Without a burst figure the continuous one counts.

So the pairings the makers sell fly here too: T-Motor matches the MN4014 with an AIR 40A and the AIR2216 with an AIR 20A, and Holybro ships the X500 V2 kit with 2216 motors and BLHeli-S 20A ESCs (links in the parts' `notes`). `web/src/rules/catalog.test.ts` keeps this table true for the Pixhawk 6C and 6X (the racing motor in the last column: for the F7 V3):

| Single ESC | MN3508 KV380 | MN3508 KV700 | AIR2216 KV920 | MN4014 KV400 | Velox V2207 KV1950 |
| --- | --- | --- | --- | --- | --- |
| `tmotor-air-40a` (2–6S) | yes | yes | yes | yes | no: the motor may draw 45 A |
| `holybro-tekko32-f4-45a` (2–6S) | yes | yes | yes | yes | only with a board that carries 180 A, such as `matek-pdb-hex` |
| `holybro-blheli-s-20a` (2–4S) | yes | yes | yes | yes, on 4S | no battery suits both |
| `hobbywing-xrotor-15a` (2–3S) | yes, on 3S | yes, on 3S | no battery suits both | no battery suits both | no battery suits both |

## Reference builds

- **`zd550-class-reference`** — Stand-in build for a ~3 kg, 550 mm, PX4-on-Pixhawk quadcopter (~2.80 kg before wiring, GNSS or payload; ~6.92 kg total max thrust). Marked `TODO(human)` until the exact BOM of the FlyZone-TwinResQ reference aircraft is finalised (see `docs/PROJECT_BRIEF.md` §10).
- **`starter-compatible`** — Complete 500 mm 4S quadcopter (`holybro-x500-v2`, `tmotor-air2216-ii-kv920`, `holybro-tekko32-f4-45a`, `apc-10x4-5-mr`, `tattu-5200mah-4s-35c`, `holybro-pixhawk-6c`, `radiomaster-rp1-v2`) with all required specs populated; intended to pass every compatibility rule.

## Deliberately incompatible combinations

Use these combinations to test and demonstrate the compatibility rules engine (rule IDs are the contract conventions described in `web/src/domain/types.ts` and `docs/PROJECT_BRIEF.md` §2a):

| Combination (part IDs) | Rule that should fire | Why it is incompatible |
| --- | --- | --- |
| `tattu-10000mah-6s-25c` + `tmotor-mn3508-kv700` | `battery-cells-vs-motor` | 6S battery exceeds the motor's 3–4S maximum cell rating. |
| `tattu-1300mah-3s-45c` + `tmotor-velox-v2207-v3-kv1950` | `battery-cells-vs-motor` | 3S battery is below the motor's 6S-only minimum cell rating. |
| `tattu-5200mah-4s-35c` + `hobbywing-xrotor-15a` | `battery-cells-vs-esc` | 4S battery exceeds the ESC's 2–3S maximum cell rating (likewise any 6S pack with `holybro-blheli-s-20a`, which is rated 2–4S). |
| `hobbywing-xrotor-15a` + `tmotor-mn4014-kv400` | `esc-cells-vs-motor` | The ESC takes 3S at most and the motor needs 4S or more, so no battery suits both. |
| `hobbywing-xrotor-15a` + `tmotor-mn3508-kv700` + `tattu-5200mah-4s-35c` + `apc-12x4-5-mr` | `esc-current` | ESC is rated 15 A continuous while the motor draws 16.1 A on 4S with a 12 in propeller (likewise `tmotor-air-40a` with `tmotor-velox-v2207-v3-kv1950`, whose limit of 45 A counts because nothing was measured). |
| `tmotor-p14x4-8-cf` + `tmotor-mn3508-kv700` + `tattu-5200mah-4s-35c` | `motor-propeller` (warning) | On 4S the maker tested the motor with propellers of up to 12 in; a 14 in one makes it draw more, so its 23 A limit counts for the ESC and the power board. |
| `tmotor-p16x5-4-cf` + `readytosky-zd550` | `propeller-size-vs-frame` | 16 in propeller exceeds the ZD550 frame's 15 in maximum propeller size (likewise `apc-12x4-5-mr` on `holybro-x500-v2`, or `apc-10x4-5-mr` on `tbs-source-one-v5`). |
| `speedybee-f7-v3` + `tmotor-air-40a` | `esc-fc-protocol` | Flight controller lists DShot300/600 only while the ESC supports PWM only, leaving no shared ESC protocol. |
| `ardupilot-apm-2-8` + `speedybee-bls-50a-4in1` | `esc-fc-protocol` | Flight controller outputs PWM only while the 4-in-1 ESC lists DShot300/600 only, leaving no shared ESC protocol. |

## Shared rules fixtures

Each file in `fixtures/rules/` supplies a complete slot map in `build`. From `web/`,
run `UPDATE_RULES=1 npm test -- src/rules/fixtures.test.ts` to regenerate
`expected` from the TypeScript engine. Review the diff, then run `npm test`
and Unity EditMode tests. Both compare ordered findings including messages
and metrics rounded to three decimal places. Since all mission parts currently
have power ratings, `unknownPowerPartId` clears that part's power only in
the fixture's private catalog copy.

## Licence

The catalog and the files beside it are licensed under [CC BY 4.0](../../LICENSES/CC-BY-4.0.txt): name "FlyZone-TwinResQ contributors" and link to this repository. The values come from the pages named in `source`. Product names belong to their owners and only say which part is meant.
