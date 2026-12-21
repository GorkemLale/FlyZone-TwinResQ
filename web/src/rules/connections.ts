// The connection solver: which part plugs into which.
//
// Every part declares what it OFFERS (ports with a capacity: ESC outputs on a power board, serial
// ports on a flight controller, Ethernet on a companion computer...) and what it NEEDS (one port
// out of several acceptable options). A maximum bipartite matching then assigns needs to ports.
// The answer depends only on the set of parts in the build, never on the order they were picked,
// and one table entry per part type covers every combination: there is no rule per pair or order.
//
// Unknown capacities (null in the catalog) are treated as "enough" and reported as info. A spec
// that is missing altogether (test fixtures) means "not modelled" and never blocks anything.
// Keep in step with Assets/_Project/Scripts/Core/Rules/Connections.cs.

import { QUAD_MOTOR_COUNT } from '../domain/types';
import type { FcPower, Finding, Link, Part, Severity, Slot } from '../domain/types';
import { finding } from './checks';
import type { TemplateArg } from './template';

export type PortKind = 'escPower' | 'fcPower' | 'rcInput' | 'serial' | 'ethernet' | 'i2c';

/** Ports of one kind on one part. */
export interface Offer {
  part: Part;
  kind: PortKind;
  /** What the ports accept (e.g. RC protocols); 'any' when not modelled. */
  tags: readonly string[] | 'any';
  /** Number of ports; null = unknown (reported), Infinity = a bus or not modelled. */
  count: number | null;
}

/** One acceptable way to satisfy a need. */
export interface Option {
  kind: PortKind;
  /** The slot whose part must offer the port. */
  host: Slot;
  /** The port must accept one of these; omitted = any port of the kind. */
  anyTag?: readonly string[];
}

interface Message {
  template: string;
  args: TemplateArg[];
}

export interface Need {
  part: Part;
  ruleId: string;
  severity: Severity;
  /** Ports needed, all alike (four single ESCs need four ESC outputs). */
  units: number;
  /** Tried in order, so the preferred connection wins when several fit. */
  options: Option[];
  /** Message when no part in the build offers a fitting port. */
  missing: Message;
  /** Message when fitting ports exist but all are taken. */
  full: Message;
}

const any = 'any' as const;
const unlimited = Number.POSITIVE_INFINITY;

/** undefined = not modelled (unlimited), null = unknown, a number = that many ports. */
function capacity(value: number | null | undefined): number | null {
  return value === undefined ? unlimited : value;
}

/** What one part offers, read from its specs. */
export function offers(part: Part): Offer[] {
  const list: Offer[] = [];
  const add = (kind: PortKind, count: number | null, tags: readonly string[] | 'any' = any) => {
    if (count !== 0) list.push({ part, kind, tags, count });
  };
  switch (part.slot) {
    case 'powerBoard':
      add('escPower', part.specs.escOutputs);
      if (part.specs.fcPower.length) add('fcPower', 1, part.specs.fcPower);
      break;
    case 'esc':
      if (part.specs.fcPower?.length) add('fcPower', 1, part.specs.fcPower);
      break;
    case 'flightController': {
      const { serialPorts, rcInputs, serialRc, ethernetPorts } = part.specs;
      add('serial', capacity(serialPorts), serialRc ?? any);
      if (rcInputs === undefined) add('rcInput', unlimited);
      else if (rcInputs.length) add('rcInput', 1, rcInputs);
      add('ethernet', capacity(ethernetPorts));
      add('i2c', unlimited); // a bus: every flight controller here has one
      break;
    }
    case 'companionComputer':
      add('ethernet', capacity(part.specs.ethernetPorts));
      add('serial', capacity(part.specs.serialPorts));
      break;
  }
  return list;
}

const FC_POWER: Record<FcPower, string> = {
  analogPowerModule: 'The {0} takes its power and battery readings from an analog power module. Choose a power board that has one.',
  digitalPowerModule: 'The {0} takes its power and battery readings from a digital (I2C) power module. Choose a power board that has one.',
  battery: 'The {0} runs on battery voltage. Feed it from a 4-in-1 ESC or a power distribution board.',
};

const NO_FREE_SERIAL = 'The {1} has no free serial port left for the {0}.';

function linkOption(link: Link, host: Slot): Option {
  return { kind: link, host };
}

/** What one part needs, given the rest of the build. */
export function needs(part: Part, build: ReadonlyMap<Slot, Part>): Need[] {
  const fc = build.get('flightController');
  const message = (template: string, ...args: TemplateArg[]): Message => ({ template, args });
  const need = (n: Omit<Need, 'part'>): Need[] => [{ part, ...n }];
  switch (part.slot) {
    case 'esc': {
      if (part.specs.channels !== 1) return [];
      const board = build.get('powerBoard');
      const outputs = board?.slot === 'powerBoard' ? board.specs.escOutputs ?? 0 : 0;
      const units = QUAD_MOTOR_COUNT / part.specs.channels;
      return need({
        ruleId: 'power-distribution', severity: 'error', units,
        options: [{ kind: 'escPower', host: 'powerBoard' }],
        missing: message('Single ESCs like the {0} need a power distribution board to share the battery current. A 4-in-1 ESC does not.', part.name),
        full: message('The {1} has {2} ESC outputs, but four single ESCs like the {0} need {3}.', part.name, board?.name ?? '', outputs, units),
      });
    }
    case 'flightController': {
      const input = part.specs.powerInput;
      if (!input) return [];
      const text = message(FC_POWER[input], part.name);
      return need({
        ruleId: 'flight-controller-power', severity: 'error', units: 1,
        options: [{ kind: 'fcPower', host: 'powerBoard', anyTag: [input] }, { kind: 'fcPower', host: 'esc', anyTag: [input] }],
        missing: text, full: text,
      });
    }
    case 'receiver': {
      const outputs = part.specs.outputs;
      if (!fc || fc.slot !== 'flightController' || !outputs) return [];
      const reads = [...new Set([...(fc.specs.rcInputs ?? []), ...(fc.specs.serialRc ?? [])])];
      return need({
        ruleId: 'receiver-link', severity: 'error', units: 1,
        options: [
          { kind: 'rcInput', host: 'flightController', anyTag: outputs },
          { kind: 'serial', host: 'flightController', anyTag: outputs },
        ],
        missing: message('The {1} cannot read the {0}: the receiver sends {2}, and the flight controller reads {3}.',
          part.name, fc.name, outputs.join(', '), reads.length ? reads.join(', ') : '-'),
        full: message(NO_FREE_SERIAL, part.name, fc.name),
      });
    }
    case 'gnss':
      if (!fc) return [];
      return need({
        ruleId: 'gnss-link', severity: 'warning', units: 1,
        options: [{ kind: 'serial', host: 'flightController' }],
        missing: message(NO_FREE_SERIAL, part.name, fc.name), full: message(NO_FREE_SERIAL, part.name, fc.name),
      });
    case 'companionComputer': {
      if (!fc) return [];
      const text = message('The {1} has no free serial or Ethernet port left for the {0}.', part.name, fc.name);
      return need({
        ruleId: 'companion-link', severity: 'warning', units: 1,
        options: [{ kind: 'serial', host: 'flightController' }, { kind: 'ethernet', host: 'flightController' }],
        missing: text, full: text,
      });
    }
    case 'gimbalCamera': {
      const links = part.specs.links;
      if (!fc || !links) return [];
      const text = message('The {0} needs a free serial port on the {1} or an Ethernet port on a companion computer, and none is left.', part.name, fc.name);
      return need({
        ruleId: 'gimbal-link', severity: 'warning', units: 1,
        options: links.flatMap(link => link === 'serial' ? [linkOption(link, 'flightController')]
          : link === 'ethernet' ? [linkOption(link, 'companionComputer')] : []),
        missing: text, full: text,
      });
    }
    case 'lidar': {
      const { links, host } = part.specs;
      if (!links || !host) return [];
      const hostPart = build.get(host);
      if (!hostPart && host === 'flightController') return [];
      const text = message('The {1} has no free port left for the {0}.', part.name, hostPart?.name ?? '');
      return need({
        ruleId: 'lidar-link', severity: 'warning', units: 1,
        options: links.flatMap(link => host === 'companionComputer' && link === 'i2c' ? [] : [linkOption(link, host)]),
        missing: hostPart ? text
          : message('The {0} sends a 3D point cloud that only a companion computer can process. Add one.', part.name),
        full: text,
      });
    }
    default:
      return [];
  }
}

function fits(option: Option, offer: Offer): boolean {
  return option.kind === offer.kind && option.host === offer.part.slot &&
    (option.anyTag === undefined || offer.tags === any || option.anyTag.some(tag => offer.tags.includes(tag)));
}

export interface Solution {
  /** For each need, how many of its units found no port. */
  unmet: number[];
  /** Offers with an unknown capacity that took at least one unit. */
  usedUnknown: Offer[];
}

/**
 * Maximum bipartite matching (Kuhn's augmenting paths) of need units to port units. Needs earlier in
 * the list keep their port once they have one, so list the ones that matter most first; within a
 * need, options are tried in order and ports of known capacity before unknown ones.
 */
export function solve(list: Need[], available: Offer[]): Solution {
  const units = list.flatMap((need, index) => Array.from({ length: need.units }, () => index));
  const ports: { offer: Offer; known: boolean }[] = [];
  for (const offer of available) {
    const count = offer.count === null || offer.count === unlimited ? units.length : offer.count;
    for (let i = 0; i < count; i++) ports.push({ offer, known: offer.count !== null });
  }
  const edges = units.map(index => {
    const result: number[] = [];
    for (const option of list[index].options) {
      for (const known of [true, false]) {
        ports.forEach((port, p) => {
          if (port.known === known && fits(option, port.offer) && !result.includes(p)) result.push(p);
        });
      }
    }
    return result;
  });
  const owner: number[] = ports.map(() => -1);
  const augment = (unit: number, seen: boolean[]): boolean => {
    for (const p of edges[unit]) {
      if (seen[p]) continue;
      seen[p] = true;
      if (owner[p] < 0 || augment(owner[p], seen)) {
        owner[p] = unit;
        return true;
      }
    }
    return false;
  };
  const matched = units.map((_, unit) => augment(unit, ports.map(() => false)));
  const unmet = list.map(() => 0);
  matched.forEach((ok, unit) => { if (!ok) unmet[units[unit]]++; });
  const usedUnknown = [...new Set(ports.filter((port, p) => !port.known && owner[p] >= 0).map(port => port.offer))];
  return { unmet, usedUnknown };
}

const UNKNOWN: Partial<Record<PortKind, string>> = {
  escPower: 'We need the number of ESC outputs on the {0} to check that every ESC gets one.',
  serial: 'We need the number of free serial ports on the {0} to check that every part gets one.',
  ethernet: 'We need the number of Ethernet ports on the {0} to check that every part gets one.',
};

/** Parts that only serve others: flagged when the build works just as well without them. */
const SUPPORT_SLOTS: readonly Slot[] = ['powerBoard'];

/** Connection findings for the parts of a build, listed in slot order. */
export function checkConnections(parts: Part[]): Finding[] {
  const build = new Map(parts.map(part => [part.slot, part] as const));
  const list = parts.flatMap(part => needs(part, build));
  const all = parts.flatMap(offers);
  const { unmet, usedUnknown } = solve(list, all);
  const findings: Finding[] = [];
  for (const part of parts) {
    if (part.slot === 'flightController' && part.specs.powerInput === null) {
      findings.push(finding('flight-controller-power', 'info', 'We need to know how the {0} is powered to check its power supply.', [part.name], part));
    }
  }
  list.forEach((need, index) => {
    if (!unmet[index]) return;
    const hosts = all.filter(offer => need.options.some(option => fits(option, offer)));
    const { template, args } = hosts.length ? need.full : need.missing;
    const involved = [need.part, ...new Set(hosts.map(offer => offer.part))];
    const board = build.get('powerBoard');
    if (need.ruleId === 'power-distribution' || need.ruleId === 'flight-controller-power') {
      if (board && !involved.includes(board)) involved.push(board);
    }
    findings.push(finding(need.ruleId, need.severity, template, args, ...involved));
  });
  for (const offer of usedUnknown) {
    const template = UNKNOWN[offer.kind];
    if (template) findings.push(finding('unknown-ports', 'info', template, [offer.part.name], offer.part));
  }
  const missed = unmet.reduce((sum, n) => sum + n, 0);
  for (const part of parts) {
    if (!SUPPORT_SLOTS.includes(part.slot)) continue;
    const without = solve(list, all.filter(offer => offer.part !== part));
    if (without.unmet.reduce((sum, n) => sum + n, 0) === missed) {
      findings.push(finding('not-needed', 'warning', 'Nothing in this build needs the {0}. Leave it out to save weight.', [part.name], part));
    }
  }
  return findings;
}
