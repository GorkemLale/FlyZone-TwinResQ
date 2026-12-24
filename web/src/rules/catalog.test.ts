import { describe, expect, it } from 'vitest';
import rawCatalog from '../../../data/parts/catalog.json';
import type { Catalog, Part, Slot } from '../domain/types';
import { evaluate } from './index';

const catalog = rawCatalog as unknown as Catalog;
const bySlot = <S extends Slot>(slot: S) => catalog.parts.filter((part): part is Extract<Part, { slot: S }> => part.slot === slot);

/** The rules that say no to every build of these three parts, over all frames, propellers, batteries and power boards; [] when one flies. */
function blockers(motor: string, esc: string, flightController: string): string[] {
  const always = new Set<string>();
  let first = true;
  for (const frame of bySlot('frame')) for (const propeller of bySlot('propeller')) for (const battery of bySlot('battery')) {
    for (const board of [null, ...bySlot('powerBoard')]) {
      const errors = new Set(evaluate({
        frame: frame.id, motor, esc, propeller: propeller.id, battery: battery.id, flightController, powerBoard: board?.id ?? null,
      }, catalog).findings.filter(f => f.severity === 'error').map(f => f.ruleId));
      if (errors.size === 0) return [];
      if (first) errors.forEach(id => always.add(id));
      else always.forEach(id => { if (!errors.has(id)) always.delete(id); });
      first = false;
    }
  }
  return [...always];
}

// A learner who picked single ESCs could not make most motors fly, although the makers sell them as sets.
describe('single ESCs and motors of the real catalog', () => {
  const flies = { kv380: 'tmotor-mn3508-kv380', kv700: 'tmotor-mn3508-kv700', kv920: 'tmotor-air2216-ii-kv920', kv400: 'tmotor-mn4014-kv400' };
  const all = Object.values(flies);
  const table: Record<string, string[]> = {
    'tmotor-air-40a': all,
    'holybro-tekko32-f4-45a': all,
    'holybro-blheli-s-20a': all, // the KV400 on 4S: this ESC takes no more
    'hobbywing-xrotor-15a': [flies.kv380, flies.kv700], // 3S at most: too few cells for the other two
  };

  it('lists every single ESC and every motor whose thrust is known', () => {
    expect(bySlot('esc').filter(part => part.specs.channels === 1).map(part => part.id).sort()).toEqual(Object.keys(table).sort());
    expect(bySlot('motor').filter(part => part.specs.maxThrustG !== null).map(part => part.id).sort()).toEqual([...all].sort());
  });

  for (const flightController of ['holybro-pixhawk-6c', 'holybro-pixhawk-6x']) {
    for (const [esc, motors] of Object.entries(table)) {
      for (const motor of all) {
        const fits = motors.includes(motor);
        it(`${esc} ${fits ? 'flies' : 'shares no battery with'} ${motor} on ${flightController}`, () => {
          if (fits) expect(blockers(motor, esc, flightController)).toEqual([]);
          else expect(blockers(motor, esc, flightController)).toContain('esc-cells-vs-motor');
        });
      }
    }
  }

  // The 5-inch racing motor: nothing measured, so its 45 A limit counts.
  it('flies the racing motor on 45 A single ESCs only', () => {
    expect(blockers('tmotor-velox-v2207-v3-kv1950', 'holybro-tekko32-f4-45a', 'speedybee-f7-v3')).toEqual([]);
    expect(blockers('tmotor-velox-v2207-v3-kv1950', 'tmotor-air-40a', 'speedybee-f7-v3')).toContain('esc-current');
  });
});

it('has the highest thrust of every motor in its table, and no row above the motor\'s limits', () => {
  for (const { id, specs } of bySlot('motor')) {
    const rows = specs.fullThrottle ?? [];
    expect(rows.some(row => row.thrustG === specs.maxThrustG), id).toBe(specs.maxThrustG !== null);
    for (const row of rows) {
      expect(row.currentA, id).toBeGreaterThan(specs.hoverCurrentA!);
      expect(row.currentA, id).toBeLessThanOrEqual(specs.maxCurrentA!);
      expect(row.cells, id).toBeLessThanOrEqual(specs.maxCells!);
    }
  }
});

it('gives no power board or lead a short-time rating below its continuous one', () => {
  for (const { id, specs } of bySlot('powerBoard')) {
    if (specs.burstCurrentA != null) expect(specs.burstCurrentA, id).toBeGreaterThanOrEqual(specs.continuousCurrentA!);
    if (specs.leadBurstCurrentA != null) expect(specs.leadBurstCurrentA, id).toBeGreaterThanOrEqual(specs.leadCurrentA!);
  }
});
