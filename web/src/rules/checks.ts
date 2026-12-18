import type {
  BatteryPart, EscPart, Finding, FlightControllerPart, FramePart, MotorPart,
  Part, PropellerPart, Severity,
} from '../domain/types';
import { ESC_MARGIN, THRUST_ERROR, THRUST_WARNING } from './thresholds';

export function finding(ruleId: string, severity: Severity, message: string, ...parts: Part[]): Finding {
  return {
    ruleId, severity, message,
    slots: parts.map(part => part.slot),
    partIds: parts.map(part => part.id),
  };
}

/** "4" when min and max agree, otherwise "3–6". */
export function cellRange(min: number, max: number): string {
  return min === max ? `${min}` : `${min}–${max}`;
}

export function checkCells(battery: BatteryPart, part: MotorPart | EscPart): Finding[] {
  const id = `battery-cells-vs-${part.slot}`;
  const { cells } = battery.specs;
  const { minCells, maxCells } = part.specs;
  if (cells === null || minCells === null || maxCells === null) {
    const missing = cells === null ? `the cell count for ${battery.name}` : `the cell range for ${part.name}`;
    return [finding(id, 'info', `We need ${missing} to check whether these parts work together.`, battery, part)];
  }
  if (cells >= minCells && cells <= maxCells) return [];
  return [finding(id, 'error',
    `The ${battery.name} battery has ${cells} cells, but the ${part.name} supports ${cellRange(minCells, maxCells)} cells.`,
    battery, part)];
}

export function checkCurrent(esc: EscPart, motor: MotorPart): Finding[] {
  const id = 'esc-current';
  const rated = esc.specs.continuousCurrentA;
  const peak = motor.specs.maxCurrentA;
  if (rated === null || peak === null) {
    return [finding(id, 'info', `We need both current ratings to compare the ${esc.name} and the ${motor.name}.`, esc, motor)];
  }
  if (rated >= peak * (1 + ESC_MARGIN)) return [];
  const low = rated < peak;
  const advice = low ? 'That is too little.' : `That leaves less than ${ESC_MARGIN * 100}% extra capacity.`;
  return [finding(id, low ? 'error' : 'warning',
    `The ${motor.name} can draw ${peak} A. The ${esc.name} can supply ${rated} A continuously. ${advice}`, esc, motor)];
}

export function checkDiameter(prop: PropellerPart, frame: FramePart): Finding[] {
  const id = 'propeller-diameter';
  const { diameterIn } = prop.specs;
  const { maxPropIn } = frame.specs;
  if (diameterIn === null || maxPropIn === null) {
    return [finding(id, 'info', `We need the diameter of the ${prop.name} and the size limit for the ${frame.name} to check the fit.`, prop, frame)];
  }
  if (diameterIn <= maxPropIn) return [];
  return [finding(id, 'error',
    `The ${prop.name} is ${diameterIn} inches across, but the ${frame.name} fits up to ${maxPropIn} inches.`, prop, frame)];
}

export function checkProtocols(controller: FlightControllerPart, esc: EscPart): Finding[] {
  const id = 'esc-protocol';
  const supported = controller.specs.escProtocols;
  const { protocols } = esc.specs;
  if (!supported.length || !protocols.length) {
    return [finding(id, 'info', `We need both protocol lists to check whether the ${controller.name} can talk to the ${esc.name}.`, controller, esc)];
  }
  if (supported.some(protocol => protocols.includes(protocol))) return [];
  return [finding(id, 'error',
    `The ${controller.name} uses ${supported.join(', ')}. The ${esc.name} uses ${protocols.join(', ')}. They share no protocol.`, controller, esc)];
}

export function checkThrust(motor: MotorPart, ratio: number, parts: Part[]): Finding[] {
  if (ratio >= THRUST_WARNING) return [];
  const low = ratio < THRUST_ERROR;
  return [finding('thrust-to-weight', low ? 'error' : 'warning',
    `With the ${motor.name}, thrust is ${ratio.toFixed(2)} times the build’s weight. Aim for at least ${THRUST_WARNING} times its weight.`, ...parts)];
}
