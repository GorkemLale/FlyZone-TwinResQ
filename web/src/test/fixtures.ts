// Test-only parts. Values are made up for tests and are NOT real products:
// every id starts with "fixture-" and every source points at example.com.
import type { Catalog } from '../domain/types';

const src = (id: string) => `https://example.com/fixtures/${id}`;

export const fixtureCatalog: Catalog = {
  version: 1,
  parts: [
    { id: 'fixture-frame-550', slot: 'frame', name: 'Fixture 550 frame', manufacturer: 'Fixture', massG: 600, source: src('frame-550'), specs: { wheelbaseMm: 550, maxPropIn: 13 } },
    { id: 'fixture-frame-250', slot: 'frame', name: 'Fixture 250 frame', manufacturer: 'Fixture', massG: 120, source: src('frame-250'), specs: { wheelbaseMm: 250, maxPropIn: 5 } },
    { id: 'fixture-motor-4s', slot: 'motor', name: 'Fixture 4S motor', manufacturer: 'Fixture', massG: 100, source: src('motor-4s'), specs: { kv: 700, minCells: 3, maxCells: 4, maxCurrentA: 20, maxThrustG: 1500, hoverCurrentA: 4 } },
    { id: 'fixture-motor-6s', slot: 'motor', name: 'Fixture 6S motor', manufacturer: 'Fixture', massG: 140, source: src('motor-6s'), specs: { kv: 400, minCells: 6, maxCells: 6, maxCurrentA: 30, maxThrustG: 2500, hoverCurrentA: 5 } },
    { id: 'fixture-motor-unknown', slot: 'motor', name: 'Fixture motor with unknown specs', manufacturer: 'Fixture', massG: null, source: src('motor-unknown'), specs: { kv: null, minCells: null, maxCells: null, maxCurrentA: null, maxThrustG: null } },
    { id: 'fixture-esc-30a', slot: 'esc', name: 'Fixture 30 A ESC', manufacturer: 'Fixture', massG: 25, source: src('esc-30a'), specs: { channels: 1, continuousCurrentA: 30, minCells: 2, maxCells: 6, protocols: ['PWM', 'DShot600'] } },
    { id: 'fixture-esc-12a-pwm', slot: 'esc', name: 'Fixture 12 A PWM ESC', manufacturer: 'Fixture', massG: 10, source: src('esc-12a'), specs: { channels: 1, continuousCurrentA: 12, minCells: 2, maxCells: 4, protocols: ['PWM'] } },
    { id: 'fixture-esc-4in1-45a', slot: 'esc', name: 'Fixture 45 A 4-in-1 ESC', manufacturer: 'Fixture', massG: 15, source: src('esc-4in1'), specs: { channels: 4, continuousCurrentA: 45, minCells: 3, maxCells: 6, protocols: ['DShot300', 'DShot600'], fcPower: ['battery'] } },
    { id: 'fixture-prop-12', slot: 'propeller', name: 'Fixture 12x4.5 propeller', manufacturer: 'Fixture', massG: 15, source: src('prop-12'), specs: { diameterIn: 12, pitchIn: 4.5, blades: 2 } },
    { id: 'fixture-prop-15', slot: 'propeller', name: 'Fixture 15x5 propeller', manufacturer: 'Fixture', massG: 25, source: src('prop-15'), specs: { diameterIn: 15, pitchIn: 5, blades: 2 } },
    { id: 'fixture-battery-4s', slot: 'battery', name: 'Fixture 4S 5000 mAh', manufacturer: 'Fixture', massG: 500, source: src('battery-4s'), specs: { cells: 4, capacityMah: 5000, cRating: 30, chemistry: 'LiPo' } },
    { id: 'fixture-battery-6s', slot: 'battery', name: 'Fixture 6S 5000 mAh', manufacturer: 'Fixture', massG: 750, source: src('battery-6s'), specs: { cells: 6, capacityMah: 5000, cRating: 30, chemistry: 'LiPo' } },
    { id: 'fixture-fc-px4', slot: 'flightController', name: 'Fixture PX4 flight controller', manufacturer: 'Fixture', massG: 40, source: src('fc-px4'), specs: { firmware: ['PX4', 'ArduPilot'], escProtocols: ['PWM', 'DShot600'], powerInput: 'analogPowerModule', serialPorts: 3, rcInputs: ['SBUS', 'PPM'], serialRc: ['CRSF'], ethernetPorts: 0 } },
    { id: 'fixture-fc-dshot-only', slot: 'flightController', name: 'Fixture DShot-only flight controller', manufacturer: 'Fixture', massG: 8, source: src('fc-dshot'), specs: { firmware: ['Betaflight'], escProtocols: ['DShot300', 'DShot600'], powerInput: 'battery', serialPorts: 2, rcInputs: [], serialRc: ['CRSF', 'SBUS'], ethernetPorts: 0 } },
    { id: 'fixture-pm-pdb', slot: 'powerBoard', name: 'Fixture power module with PDB', manufacturer: 'Fixture', massG: 20, source: src('pm-pdb'), specs: { escOutputs: 4, continuousCurrentA: 100, minCells: 2, maxCells: 6, fcPower: ['analogPowerModule', 'battery'] } },
    { id: 'fixture-pdb-6', slot: 'powerBoard', name: 'Fixture 6-output PDB', manufacturer: 'Fixture', massG: 10, source: src('pdb-6'), specs: { escOutputs: 6, continuousCurrentA: 120, minCells: 2, maxCells: 6, fcPower: ['battery'] } },
    { id: 'fixture-pm-only', slot: 'powerBoard', name: 'Fixture power module', manufacturer: 'Fixture', massG: 15, source: src('pm-only'), specs: { escOutputs: 0, continuousCurrentA: 100, minCells: 2, maxCells: 6, fcPower: ['analogPowerModule'] } },
    { id: 'fixture-rx-crsf', slot: 'receiver', name: 'Fixture CRSF receiver', manufacturer: 'Fixture', massG: 2, source: src('rx-crsf'), specs: { outputs: ['CRSF'] } },
    { id: 'fixture-rx-sbus', slot: 'receiver', name: 'Fixture SBUS receiver', manufacturer: 'Fixture', massG: 4, source: src('rx-sbus'), specs: { outputs: ['SBUS'] } },
    { id: 'fixture-rx-pwm', slot: 'receiver', name: 'Fixture PWM receiver', manufacturer: 'Fixture', massG: 6, source: src('rx-pwm'), specs: { outputs: ['PWM'] } },
    { id: 'fixture-lidar-10w', slot: 'lidar', name: 'Fixture 10 W LiDAR', manufacturer: 'Fixture', massG: 200, source: src('lidar-10w'), specs: { powerW: 10, links: ['serial'], host: 'flightController' }, dimensionsMm: { lengthMm: 70, widthMm: 70, heightMm: 60 } },
    { id: 'fixture-gnss-1w', slot: 'gnss', name: 'Fixture 1 W GNSS', manufacturer: 'Fixture', massG: 30, source: src('gnss-1w'), specs: { powerW: 1 } },
    { id: 'fixture-computer-unknown-power', slot: 'companionComputer', name: 'Fixture computer with unknown power', manufacturer: 'Fixture', massG: 50, source: src('computer'), specs: { powerW: null, ethernetPorts: 1, serialPorts: null } },
    { id: 'fixture-computer-1eth', slot: 'companionComputer', name: 'Fixture computer with one Ethernet port', manufacturer: 'Fixture', massG: 40, source: src('computer-1eth'), specs: { powerW: 5, ethernetPorts: 1, serialPorts: 0 } },
    { id: 'fixture-gimbal', slot: 'gimbalCamera', name: 'Fixture gimbal', manufacturer: 'Fixture', massG: 100, source: src('gimbal'), specs: { powerW: 5, links: ['serial', 'ethernet'], inputVoltageV: '11-25.2' } },
    { id: 'fixture-lidar-3d', slot: 'lidar', name: 'Fixture 3D LiDAR', manufacturer: 'Fixture', massG: 250, source: src('lidar-3d'), specs: { powerW: 6, links: ['ethernet'], host: 'companionComputer' } },
  ],
  referenceBuilds: [
    {
      id: 'fixture-good-build',
      name: 'Fixture compatible build',
      slots: { frame: 'fixture-frame-550', motor: 'fixture-motor-4s', esc: 'fixture-esc-30a', propeller: 'fixture-prop-12', battery: 'fixture-battery-4s', flightController: 'fixture-fc-px4', powerBoard: 'fixture-pm-pdb' },
    },
  ],
};
