import { MISSION_SLOTS, QUAD_MOTOR_COUNT, REQUIRED_SLOTS, SLOTS } from '../domain/types';
import type { BatteryPart, Evaluate, Finding, MissionPart, Part, Severity } from '../domain/types';
import {
  checkBoardCurrent, checkBoardLead, checkCellOverlap, checkCells, checkEscBoard, checkFirmware, checkCurrent, checkDiameter, checkPropellerLoad, checkProtocols, checkSupplyVoltage, checkThrust, finding, motorLoad,
} from './checks';
import { checkConnections } from './connections';
import { NOMINAL_CELL_VOLTAGE, USABLE_CAPACITY } from './thresholds';

const order: Record<Severity, number> = { error: 0, warning: 1, info: 2 };

function quantity(part: Part): number {
  if (part.slot === 'esc') return QUAD_MOTOR_COUNT / part.specs.channels;
  return part.slot === 'motor' || part.slot === 'propeller' ? QUAD_MOTOR_COUNT : 1;
}

function weight(parts: Part[]): number | null {
  let total = 0;
  for (const part of parts) {
    if (part.massG === null) return null;
    total += part.massG * quantity(part);
  }
  return parts.length ? total : null;
}

function isMission(part: Part): part is MissionPart {
  return (MISSION_SLOTS as readonly string[]).includes(part.slot);
}

/** Sum of the mission parts' power, or null when one is unknown. */
function payloadPower(parts: MissionPart[]): number | null {
  let total = 0;
  for (const part of parts) {
    if (part.specs.powerW === null) return null;
    total += part.specs.powerW;
  }
  return total;
}

/** Nominal pack voltage, or null when the cell count or chemistry is unknown. */
function packVoltage(battery: BatteryPart): number | null {
  const { cells, chemistry } = battery.specs;
  return cells === null || chemistry === null ? null : cells * NOMINAL_CELL_VOLTAGE[chemistry];
}

export const evaluate: Evaluate = (build, catalog) => {
  const parts = SLOTS.flatMap(slot =>
    catalog.parts.find(part => part.slot === slot && part.id === build[slot]) ?? []);
  const findings: Finding[] = [];
  for (const slot of REQUIRED_SLOTS) {
    if (parts.some(part => part.slot === slot)) continue;
    const label = slot === 'flightController' ? 'flight controller' : slot === 'esc' ? 'ESC' : slot;
    // One whole sentence per slot, so each can be translated on its own.
    const message = `Choose a part for the ${label} slot.`;
    findings.push({
      ruleId: 'missing-slot', severity: 'error', message, template: message, args: [],
      slots: [slot], partIds: [],
    });
  }

  const motor = parts.find(part => part.slot === 'motor');
  const battery = parts.find(part => part.slot === 'battery');
  const esc = parts.find(part => part.slot === 'esc');
  const frame = parts.find(part => part.slot === 'frame');
  const prop = parts.find(part => part.slot === 'propeller');
  const controller = parts.find(part => part.slot === 'flightController');
  const board = parts.find(part => part.slot === 'powerBoard');
  if (battery && motor) findings.push(...checkCells(battery, motor));
  if (battery && esc) findings.push(...checkCells(battery, esc));
  if (battery && board) findings.push(...checkCells(battery, board));
  // A flight controller behind a power module has no cell range of its own: check only a stated one.
  if (battery && controller && (controller.specs.minCells != null || controller.specs.maxCells != null)) {
    findings.push(...checkCells(battery, controller));
  }
  if (esc && motor) findings.push(...checkCellOverlap(esc, motor));
  if (motor) {
    const load = motorLoad(motor, esc, prop, battery);
    if (prop) findings.push(...checkPropellerLoad(motor, prop, load));
    if (esc) findings.push(...checkCurrent(esc, motor, load.amps));
    if (board) findings.push(...checkBoardCurrent(board, motor, load.amps), ...checkBoardLead(board, motor, load.amps));
  }
  if (controller) findings.push(...checkFirmware(controller, parts));
  if (prop && frame) findings.push(...checkDiameter(prop, frame));
  if (controller && esc) findings.push(...checkProtocols(controller, esc));
  if (battery) for (const part of parts) findings.push(...checkSupplyVoltage(battery, part));
  const clash = esc && board ? checkEscBoard(esc, board) : [];
  findings.push(...clash);
  // A board that cannot be fitted at all is not also "not needed".
  findings.push(...checkConnections(parts).filter(f => !(clash.length && f.ruleId === 'not-needed' && f.slots.includes('powerBoard'))));

  for (const part of parts) {
    if (part.massG === null) {
      findings.push(finding('unknown-mass', 'info', 'We need the mass of the {0} to calculate total weight.', [part.name], part));
    }
  }
  const allUpWeightG = weight(parts);
  const thrust = motor?.specs.maxThrustG;
  if (motor && thrust == null) {
    findings.push(finding('unknown-thrust', 'info', 'We need the maximum thrust of the {0} to estimate hover throttle.', [motor.name], motor));
  }
  const totalMaxThrustG = thrust == null ? null : thrust * QUAD_MOTOR_COUNT;
  const thrustToWeight = allUpWeightG && totalMaxThrustG !== null ? totalMaxThrustG / allUpWeightG : null;
  // This linear estimate simplifies the relationship between throttle and thrust.
  const hoverThrottle = totalMaxThrustG && allUpWeightG !== null ? allUpWeightG / totalMaxThrustG : null;
  if (motor && thrustToWeight !== null) findings.push(...checkThrust(motor, thrustToWeight, parts));

  const capacity = battery?.specs.capacityMah;
  const current = motor?.specs.hoverCurrentA;
  if (battery && capacity == null) {
    findings.push(finding('battery-capacity', 'info', 'We need the capacity of the {0} battery to estimate flight time.', [battery.name], battery));
  }
  if (motor && !current) {
    findings.push(finding('hover-current', 'info', 'We need a positive hover current for the {0} to estimate flight time.', [motor.name], motor));
  }

  const mission = parts.filter(isMission);
  for (const part of mission) {
    if (part.specs.powerW === null) {
      findings.push(finding('unknown-power', 'info', 'We need the power draw of the {0} to estimate flight time.', [part.name], part));
    }
  }
  const payloadPowerW = payloadPower(mission);
  const voltage = battery ? packVoltage(battery) : null;
  if (battery && payloadPowerW && voltage === null) {
    findings.push(finding('pack-voltage', 'info', 'We need the cell count and chemistry of the {0} battery to include the mission parts in flight time.', [battery.name], battery));
  }
  const payloadCurrentA = payloadPowerW === 0 ? 0 : payloadPowerW !== null && voltage ? payloadPowerW / voltage : null;
  const flightTimeMin = capacity != null && current && payloadCurrentA !== null
    ? (capacity / 1000 * USABLE_CAPACITY) / (current * QUAD_MOTOR_COUNT + payloadCurrentA) * 60
    : null;
  return {
    findings: findings.sort((a, b) => order[a.severity] - order[b.severity]),
    metrics: { allUpWeightG, totalMaxThrustG, thrustToWeight, hoverThrottle, flightTimeMin, payloadPowerW },
  };
};
