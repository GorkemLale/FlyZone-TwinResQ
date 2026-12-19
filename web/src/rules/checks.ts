import type {
  BatteryPart, EscPart, Finding, FlightControllerPart, FramePart, MotorPart,
  Part, PropellerPart, Severity,
} from '../domain/types';
import { fill } from './template';
import type { TemplateArg } from './template';
import { ESC_MARGIN, THRUST_ERROR, THRUST_WARNING } from './thresholds';

/** A finding whose message is `template` filled with `args`, so the UI can translate the template. */
export function finding(
  ruleId: string, severity: Severity, template: string, args: TemplateArg[], ...parts: Part[]
): Finding {
  return {
    ruleId, severity, message: fill(template, args), template, args,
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
    return [cells === null
      ? finding(id, 'info', 'We need the cell count for {0} to check whether these parts work together.', [battery.name], battery, part)
      : finding(id, 'info', 'We need the cell range for {0} to check whether these parts work together.', [part.name], battery, part)];
  }
  if (cells >= minCells && cells <= maxCells) return [];
  return [finding(id, 'error', 'The {0} battery has {1} cells, but the {2} supports {3} cells.',
    [battery.name, cells, part.name, cellRange(minCells, maxCells)], battery, part)];
}

export function checkCurrent(esc: EscPart, motor: MotorPart): Finding[] {
  const id = 'esc-current';
  const rated = esc.specs.continuousCurrentA;
  const peak = motor.specs.maxCurrentA;
  if (rated === null || peak === null) {
    return [finding(id, 'info', 'We need both current ratings to compare the {0} and the {1}.', [esc.name, motor.name], esc, motor)];
  }
  if (rated >= peak * (1 + ESC_MARGIN)) return [];
  const low = rated < peak;
  return [low
    ? finding(id, 'error', 'The {0} can draw {1} A. The {2} can supply {3} A continuously. That is too little.',
      [motor.name, peak, esc.name, rated], esc, motor)
    : finding(id, 'warning', 'The {0} can draw {1} A. The {2} can supply {3} A continuously. That leaves less than {4}% extra capacity.',
      [motor.name, peak, esc.name, rated, ESC_MARGIN * 100], esc, motor)];
}

export function checkDiameter(prop: PropellerPart, frame: FramePart): Finding[] {
  const id = 'propeller-diameter';
  const { diameterIn } = prop.specs;
  const { maxPropIn } = frame.specs;
  if (diameterIn === null || maxPropIn === null) {
    return [finding(id, 'info', 'We need the diameter of the {0} and the size limit for the {1} to check the fit.', [prop.name, frame.name], prop, frame)];
  }
  if (diameterIn <= maxPropIn) return [];
  return [finding(id, 'error', 'The {0} is {1} inches across, but the {2} fits up to {3} inches.',
    [prop.name, diameterIn, frame.name, maxPropIn], prop, frame)];
}

export function checkProtocols(controller: FlightControllerPart, esc: EscPart): Finding[] {
  const id = 'esc-protocol';
  const supported = controller.specs.escProtocols;
  const { protocols } = esc.specs;
  if (!supported.length || !protocols.length) {
    return [finding(id, 'info', 'We need both protocol lists to check whether the {0} can talk to the {1}.', [controller.name, esc.name], controller, esc)];
  }
  if (supported.some(protocol => protocols.includes(protocol))) return [];
  return [finding(id, 'error', 'The {0} uses {1}. The {2} uses {3}. They share no protocol.',
    [controller.name, supported.join(', '), esc.name, protocols.join(', ')], controller, esc)];
}

export function checkThrust(motor: MotorPart, ratio: number, parts: Part[]): Finding[] {
  if (ratio >= THRUST_WARNING) return [];
  const low = ratio < THRUST_ERROR;
  return [finding('thrust-to-weight', low ? 'error' : 'warning',
    'With the {0}, thrust is {1:F2} times the build’s weight. Aim for at least {2} times its weight.',
    [motor.name, ratio, THRUST_WARNING], ...parts)];
}
