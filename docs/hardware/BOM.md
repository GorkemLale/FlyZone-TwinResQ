# Parts list of the reference quadcopter

There are two lists here: a complete build from the parts in our catalog, and the team's real aircraft, whose list is still open. No value is guessed. Each one has a source, and `TODO(human)` marks what nobody has confirmed yet.

**Nothing in this repository flies a real aircraft.** On the real one, flight-critical control stays on the Pixhawk with PX4 ([project brief](../PROJECT_BRIEF.md), section 3).

## A build from the catalog

This is the build `zd550-class-reference` in [`data/parts/catalog.json`](../../data/parts/catalog.json): 550 mm, 6S, PX4 on a Pixhawk 6C. It stands in for the real aircraft until that list is known. The rules engine finds no problem in it.

| Part | Product | Catalog ID | Quantity | Mass of one (g) | Source |
|---|---|---|---|---|---|
| Frame | Readytosky ZD550 550mm Carbon Fiber Frame | `readytosky-zd550` | 1 | 630 | [page](https://xyzhobby.com/product/zd550-full-carbon-fiber-quadcopter-frame/) |
| Motor | T-Motor MN3508 KV380 | `tmotor-mn3508-kv380` | 4 | 103 | [page](https://www.robotshop.com/products/tmotor-uav-brushless-motor-mn3508-kv38) |
| ESC (speed controller) | T-Motor AIR 40A ESC | `tmotor-air-40a` | 4 | 26 | [page](https://store.tmotor.com/goods-368.html) |
| Propeller | T-Motor P14x4.8 CF Propeller | `tmotor-p14x4-8-cf` | 4 (2 turn clockwise, 2 counter-clockwise) | 15 | [page](https://store.tmotor.com/goods-787.html) |
| Battery | Tattu Plus 10000mAh 22.2V 25C 6S1P LiPo | `tattu-10000mah-6s-25c` | 1 | 1517 | [page](https://gensace.de/tattu-10000mah-6s-22-2v-lipo-battery.html) |
| Flight controller | Holybro Pixhawk 6C (Plastic Case) | `holybro-pixhawk-6c` | 1 | 34.6 | [page](https://holybro.com/products/pixhawk-6c) |
| Power board | Holybro PM07 Power Module with PDB | `holybro-pm07` | 1 | 40.3 | [page](https://docs.holybro.com/power-module-and-pdb/power-module/pm07-quick-start-guide) |

Together these parts weigh 2,798 g, without wires, receiver and GNSS module. A real aircraft also needs a receiver, so that a pilot can always take over.

## The real aircraft

What is known:

| Property | Value | Source |
|---|---|---|
| Airframe | 550 mm class, X configuration | [Project brief](../PROJECT_BRIEF.md), section 6; issue #24 |
| Mass | About 3.0 kg | Project brief, section 6. `TODO(human)`: with or without LiDAR and companion computer? |
| Hover throttle | About 60% | Project brief, section 6: the target for the simulator |
| Flight controller | Pixhawk with PX4 | Project brief, section 3. `TODO(human)`: board revision, PX4 version |
| Battery capacity | 3300 mAh | `BATT_CAPACITY` of the flight controller, issue #24. `TODO(human)`: compare with the label |
| Low battery voltage | 10.5 V | `BATT_LOW_VOLT`, issue #24. `TODO(human)`: whole pack or one cell, and how many cells? |

What the team still has to fill in (`TODO(human)`): for every part the exact product, its mass, a source, and the licence of its design files.

| Part | Quantity | Also needed |
|---|---|---|
| Frame | 1 | Does the kit include landing gear and power distribution? |
| Motors | 4 | KV, voltage range, highest current |
| ESCs | 4 single or one 4-in-1 | Continuous and burst current, voltage range |
| Propellers | 4 (2 clockwise, 2 counter-clockwise) | Diameter, pitch, material |
| Battery | 1 | Chemistry, cells, C rating, connector |
| Power module or distribution board | `TODO(human)` | Is it part of the frame or the flight controller kit? |
| Receiver | 1 | Needed for manual control at any time |
| GNSS and compass, telemetry radio | `TODO(human)` | |
| Landing gear, screws, wires, dampers | `TODO(human)` | |
| LiDAR (Unitree L2) | 0 or 1 | Mass with its mount and cable |
| Companion computer | 0 or 1 | Advises only; never replaces manual control or failsafes |
| Camera and video transmitter | 0 or 1 | |
| Own mounts and brackets | `TODO(human)` | Design files, see [CAD.md](CAD.md) |

## Rules for this list

1. Enter only values from a datasheet, a maker's or shop's page, a parameter file or a measurement.
2. A part that is also in the catalog keeps the same ID and the same values here.
3. A 3D model made by somebody else must be openly licensed and listed in [ASSETS.md](../ASSETS.md).
4. Give the mass of one piece and the quantity.

## Licence

Copyright 2026 FlyZone-TwinResQ contributors. The documents and design files in `docs/hardware/` describe Open Hardware and are licensed under the [CERN-OHL-P v2](../../LICENSES/CERN-OHL-P-2.0.txt). You may redistribute and modify them and make products using them under the terms of the CERN-OHL-P v2 (https://cern.ch/cern-ohl). They are distributed WITHOUT ANY EXPRESS OR IMPLIED WARRANTY, INCLUDING OF MERCHANTABILITY, SATISFACTORY QUALITY AND FITNESS FOR A PARTICULAR PURPOSE. Please see the CERN-OHL-P v2 for applicable conditions.
