import { QUAD_MOTOR_COUNT } from '../domain/types';
import type {
  BatteryPart, EscPart, Finding, FlightControllerPart, FramePart, MotorPart,
  Part, PowerBoardPart, PropellerPart, Severity, ThrottleRow,
} from '../domain/types';
import { fill } from './template';
import type { TemplateArg } from './template';
import {
  ESC_MARGIN, FULL_CELL_VOLTAGE, NOMINAL_CELL_VOLTAGE, REGULATED_RAIL_V, THRUST_ERROR, THRUST_WARNING,
} from './thresholds';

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

export function checkCells(battery: BatteryPart, part: MotorPart | EscPart | PowerBoardPart | FlightControllerPart): Finding[] {
  const id = `battery-cells-vs-${part.slot}`;
  const { cells } = battery.specs;
  const minCells = part.specs.minCells ?? null;
  const maxCells = part.specs.maxCells ?? null;
  if (cells === null) {
    return [finding(id, 'info', 'We need the cell count for {0} to check whether these parts work together.', [battery.name], battery, part)];
  }
  // Each known limit counts on its own: an unknown minimum does not hide a known maximum.
  if (minCells !== null && maxCells !== null) {
    if (cells >= minCells && cells <= maxCells) return [];
    return [finding(id, 'error', 'The {0} battery has {1} cells, but the {2} supports {3} cells.',
      [battery.name, cells, part.name, cellRange(minCells, maxCells)], battery, part)];
  }
  if (maxCells !== null && cells > maxCells) {
    return [finding(id, 'error', 'The {0} battery has {1} cells, but the {2} supports at most {3} cells.',
      [battery.name, cells, part.name, maxCells], battery, part)];
  }
  if (minCells !== null && cells < minCells) {
    return [finding(id, 'error', 'The {0} battery has {1} cells, but the {2} needs at least {3} cells.',
      [battery.name, cells, part.name, minCells], battery, part)];
  }
  return [finding(id, 'info', 'We need the cell range for {0} to check whether these parts work together.', [part.name], battery, part)];
}

/** An ESC and a motor that no battery suits: one needs more cells than the other takes. */
export function checkCellOverlap(esc: EscPart, motor: MotorPart): Finding[] {
  const tooFew = (low: EscPart | MotorPart, high: EscPart | MotorPart) =>
    low.specs.maxCells !== null && high.specs.minCells !== null && low.specs.maxCells < high.specs.minCells;
  const [high, low] = tooFew(esc, motor) ? [motor, esc] : tooFew(motor, esc) ? [esc, motor] : [];
  if (!high || !low) return [];
  return [finding('esc-cells-vs-motor', 'error', 'The {0} needs at least {1} cells, but the {2} takes at most {3}. No battery suits both.',
    [high.name, high.specs.minCells!, low.name, low.specs.maxCells!], esc, motor)];
}

/** What one motor draws at most, and the biggest propeller its maker tested when the build's is bigger still. */
export interface MotorLoad {
  amps: number | null;
  biggestTested: ThrottleRow | null;
}

/**
 * The most current one motor draws at full throttle in this build. Every row measured with a propeller at least as big,
 * on at least as many cells, is an upper limit; on fewer cells the motor draws less, at least in proportion to the
 * voltage. The motor's own limit counts while nothing was measured, or when the propeller is bigger than any the maker
 * tested. A part that is not chosen yet counts as in the row of the motor's highest thrust, on a battery the ESC takes.
 */
export function motorLoad(motor: MotorPart, esc?: EscPart, prop?: PropellerPart, battery?: BatteryPart): MotorLoad {
  const { fullThrottle, maxCurrentA, maxThrustG } = motor.specs;
  const rows = fullThrottle ?? [];
  const usual = rows.find(row => row.thrustG === maxThrustG);
  if (!usual) return { amps: maxCurrentA, biggestTested: null };
  const cells = battery?.specs.cells ?? Math.min(usual.cells, esc?.specs.maxCells ?? usual.cells);
  const size = prop?.specs.diameterIn ?? usual.propIn;
  const enoughCells = rows.filter(row => row.cells >= cells);
  const limits = enoughCells.filter(row => row.propIn >= size).map(row => row.currentA * cells / row.cells);
  if (limits.length) return { amps: Math.round(Math.min(...limits) * 100) / 100, biggestTested: null };
  const biggest = Math.max(...enoughCells.map(row => row.propIn));
  return { amps: maxCurrentA, biggestTested: enoughCells.find(row => row.propIn === biggest) ?? null };
}

/** A propeller bigger than the maker tested: the ESC and the power board then have to carry the motor's own limit. */
export function checkPropellerLoad(motor: MotorPart, prop: PropellerPart, { biggestTested }: MotorLoad): Finding[] {
  if (!biggestTested) return [];
  return [finding('motor-propeller', 'warning',
    'The maker tested the {0} on {1} cells with propellers of up to {2} inches. The {3} is bigger, so the motor draws more current and can overheat. Choose a smaller propeller.',
    [motor.name, biggestTested.cells, biggestTested.propIn, prop.name], motor, prop)];
}

export function checkCurrent(esc: EscPart, motor: MotorPart, peak: number | null): Finding[] {
  const id = 'esc-current';
  const rated = esc.specs.continuousCurrentA;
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

/**
 * The power board carries the current of all four motors. Full throttle lasts seconds, so the board's rating for up to
 * a minute counts; its continuous rating is for the hover, which draws far less.
 */
export function checkBoardCurrent(board: PowerBoardPart, motor: MotorPart, each: number | null): Finding[] {
  const id = 'power-board-current';
  const rated = boardRating(board);
  if (rated === null || each === null) {
    return [finding(id, 'info', 'We need both current ratings to compare the {0} and the {1}.', [board.name, motor.name], board, motor)];
  }
  const total = each * QUAD_MOTOR_COUNT;
  if (rated >= total * (1 + ESC_MARGIN)) return [];
  const low = rated < total;
  return [low
    ? finding(id, 'error', 'The four {0} motors can draw {1} A together. The {2} can carry {3} A at most. That is too little.',
      [motor.name, total, board.name, rated], board, motor)
    : finding(id, 'warning', 'The four {0} motors can draw {1} A together. The {2} can carry {3} A at most. That leaves less than {4}% extra capacity.',
      [motor.name, total, board.name, rated, ESC_MARGIN * 100], board, motor)];
}

function boardRating(board: PowerBoardPart): number | null {
  return board.specs.burstCurrentA ?? board.specs.continuousCurrentA;
}

/** A board with ESC outputs shares the battery among single ESCs; an unknown count still means it has some. */
export function distributes(board: PowerBoardPart): boolean {
  return board.specs.escOutputs !== 0;
}

/** A 4-in-1 ESC shares the battery itself: a distribution board would do the same job in the same place. */
export function checkEscBoard(esc: EscPart, board: PowerBoardPart): Finding[] {
  if (esc.specs.channels === 1 || !distributes(board)) return [];
  return [finding('esc-board-clash', 'error',
    'The {0} shares the battery among the four motors itself, so it cannot be fitted with the {1}, a distribution board for single ESCs. Leave the board out, or use a power module without ESC outputs.',
    [esc.name, board.name], esc, board)];
}

/** The battery lead a board comes with can be rated lower than the board itself. As for the board, up to a minute counts. */
export function checkBoardLead(board: PowerBoardPart, motor: MotorPart, each: number | null): Finding[] {
  const lead = board.specs.leadBurstCurrentA ?? board.specs.leadCurrentA ?? null;
  if (lead === null || each === null) return [];
  const total = each * QUAD_MOTOR_COUNT;
  // A board too small for the motors is already an error: the lead adds nothing to that.
  const rated = boardRating(board);
  if (lead >= total || (rated !== null && rated < total)) return [];
  return [finding('power-board-lead', 'warning',
    'The battery lead and plug that come with the {0} carry {1} A at most, but the four {2} motors can draw {3} A. Fit thicker wire and a bigger plug.',
    [board.name, lead, motor.name, total], board, motor)];
}

/** "4.3" < "4.3.1" < "4.10". */
export function compareVersions(a: string, b: string): number {
  const x = a.split('.').map(Number);
  const y = b.split('.').map(Number);
  for (let i = 0; i < Math.max(x.length, y.length); i++) {
    const d = (x[i] ?? 0) - (y[i] ?? 0);
    if (d) return Math.sign(d);
  }
  return 0;
}

/** A version from the catalog; anything else (a number, an object) is not modelled. */
function versionOf(map: unknown, name: string): string | undefined {
  if (typeof map !== 'object' || map === null) return undefined;
  const value = (map as Record<string, unknown>)[name];
  return typeof value === 'string' ? value : undefined;
}

/** Whether one firmware can carry a part on this controller: no stated limit, or new enough. */
function runs(controller: FlightControllerPart, part: Part, name: string): boolean {
  const max = versionOf(controller.specs.firmwareMax, name);
  const min = versionOf((part.specs as { firmwareMin?: unknown }).firmwareMin, name);
  return max === undefined || min === undefined || compareVersions(max, min) >= 0;
}

/**
 * Parts that need newer firmware than the flight controller can run. The controller runs one firmware for all of them,
 * so besides each part on its own, one firmware must suit them all.
 */
export function checkFirmware(controller: FlightControllerPart, parts: Part[]): Finding[] {
  const names = controller.specs.firmware;
  if (!controller.specs.firmwareMax || !names.length) return [];
  const findings: Finding[] = [];
  const limited = parts.filter(part => {
    const min = (part.specs as { firmwareMin?: unknown }).firmwareMin;
    return part !== controller && typeof min === 'object' && min !== null && !Array.isArray(min);
  });
  for (const part of limited) {
    if (names.some(name => runs(controller, part, name))) continue;
    const name = names[0];
    findings.push(finding('firmware-version', 'error', 'The {0} needs {1} {2} or newer, but the {3} can only run up to {1} {4}.',
      [part.name, name, versionOf((part.specs as { firmwareMin?: unknown }).firmwareMin, name) ?? '', controller.name,
        versionOf(controller.specs.firmwareMax, name) ?? ''], part, controller));
  }
  if (!findings.length && limited.length > 1 && !names.some(name => limited.every(part => runs(controller, part, name)))) {
    findings.push(finding('firmware-version', 'error', 'No firmware the {0} can run supports all of these parts at once: {1}.',
      [controller.name, limited.map(part => part.name).join(', ')], controller, ...limited));
  }
  return findings;
}

/** "11-25.2" or 5 as [min, max] volts; null when it is not a range. */
export function voltageRange(value: unknown): [number, number] | null {
  if (typeof value === 'number') return [value, value];
  if (typeof value !== 'string') return null;
  const match = /^\s*(\d+(?:\.\d+)?)\s*-\s*(\d+(?:\.\d+)?)\s*$/.exec(value);
  return match ? [Number(match[1]), Number(match[2])] : null;
}

/** Parts that only run above the 5 V rail take battery voltage: the pack must stay inside their range. */
export function checkSupplyVoltage(battery: BatteryPart, part: Part): Finding[] {
  const specs = part.specs as Record<string, unknown>;
  const range = voltageRange(specs.inputVoltageV);
  const { cells, chemistry } = battery.specs;
  if (!range || range[0] <= REGULATED_RAIL_V || cells === null || chemistry === null) return [];
  const [min, max] = range;
  // Rounded to millivolts, so 6 × 4.2 V is exactly 25.2 V and not 25.200000000000003.
  const full = Math.round(cells * FULL_CELL_VOLTAGE[chemistry] * 1000) / 1000;
  const nominal = Math.round(cells * NOMINAL_CELL_VOLTAGE[chemistry] * 1000) / 1000;
  // Shown to a tenth of a volt, rounded from whole millivolts so both engines print the same digits.
  const tenths = (volts: number) => Math.round(Math.round(volts * 1000) / 100) / 10;
  if (full > max) {
    return [finding('supply-voltage', 'error', 'The {0} works on {1}–{2} V, but the {3} battery reaches {4:F1} V when full.',
      [part.name, min, max, battery.name, tenths(full)], battery, part)];
  }
  if (nominal < min) {
    return [finding('supply-voltage', 'error', 'The {0} works on {1}–{2} V, but the {3} battery gives only {4:F1} V.',
      [part.name, min, max, battery.name, tenths(nominal)], battery, part)];
  }
  return [];
}
