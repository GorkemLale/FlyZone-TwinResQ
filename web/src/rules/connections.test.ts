import { describe, expect, it } from 'vitest';
import type { Build, Catalog, Part } from '../domain/types';
import { fixtureCatalog } from '../test/fixtures';
import { solve } from './connections';
import type { Need, Offer } from './connections';
import { evaluate } from './index';

const good = fixtureCatalog.referenceBuilds[0].slots;
function run(changes: Build = {}, catalog: Catalog = fixtureCatalog) {
  return evaluate({ ...good, ...changes }, catalog);
}
function ids(changes: Build = {}, catalog: Catalog = fixtureCatalog) {
  return run(changes, catalog).findings.map(f => `${f.severity}:${f.ruleId}`);
}
function edit(id: string, change: (part: Part) => void): Catalog {
  const catalog = structuredClone(fixtureCatalog);
  change(catalog.parts.find(part => part.id === id)!);
  return catalog;
}

describe('power distribution', () => {
  it('needs a board with ESC outputs for single ESCs', () => {
    const { findings } = run({ powerBoard: null });
    expect(findings.map(f => `${f.severity}:${f.ruleId}`)).toEqual(['error:power-distribution', 'error:flight-controller-power']);
    expect(findings[0]).toMatchObject({ partIds: ['fixture-esc-30a'] });
    expect(findings[0].message)
      .toBe('Single ESCs like the Fixture 30 A ESC need a power distribution board to share the battery current. A 4-in-1 ESC does not.');
  });

  it('accepts single ESCs on a board with enough outputs', () => {
    expect(ids()).toEqual([]);
    expect(ids({ powerBoard: 'fixture-pdb-6', flightController: 'fixture-fc-dshot-only', esc: 'fixture-esc-4in1-45a' }))
      .toEqual(['warning:not-needed']);
  });

  it('says a power module without ESC outputs cannot feed single ESCs', () => {
    const { findings } = run({ powerBoard: 'fixture-pm-only' });
    expect(findings).toMatchObject([
      { ruleId: 'power-distribution', severity: 'error', partIds: ['fixture-esc-30a', 'fixture-pm-only'] },
    ]);
  });

  it('counts the outputs: four single ESCs do not fit on three', () => {
    const catalog = edit('fixture-pm-pdb', part => { if (part.slot === 'powerBoard') part.specs.escOutputs = 3; });
    const finding = run({}, catalog).findings[0];
    expect(finding).toMatchObject({ ruleId: 'power-distribution', severity: 'error' });
    expect(finding.message).toBe('The Fixture power module with PDB has 3 ESC outputs, but four single ESCs like the Fixture 30 A ESC need 4.');
  });

  it('needs no board for a 4-in-1 ESC that feeds a battery-powered flight controller', () => {
    expect(ids({ powerBoard: null, esc: 'fixture-esc-4in1-45a', flightController: 'fixture-fc-dshot-only' })).toEqual([]);
  });

  it('flags a board that nothing needs', () => {
    const { findings } = run({ powerBoard: 'fixture-pm-pdb', esc: 'fixture-esc-4in1-45a', flightController: 'fixture-fc-dshot-only' });
    expect(findings).toMatchObject([{ ruleId: 'not-needed', severity: 'warning', partIds: ['fixture-pm-pdb'] }]);
  });

  it('reports unknown ESC outputs as info and lets them through', () => {
    const catalog = edit('fixture-pm-pdb', part => { if (part.slot === 'powerBoard') part.specs.escOutputs = null; });
    expect(ids({}, catalog)).toEqual(['info:unknown-ports']);
  });

  it.each([[79, 'error'], [80, 'warning'], [95, 'warning'], [96, undefined]] as const)(
    'checks a %i A board against four 20 A motors', (rating, severity) => {
      const catalog = edit('fixture-pm-pdb', part => { if (part.slot === 'powerBoard') part.specs.continuousCurrentA = rating; });
      expect(run({}, catalog).findings.find(f => f.ruleId === 'power-board-current')?.severity).toBe(severity);
    });

  it('checks the battery against the board and a flight controller that states a cell range', () => {
    expect(ids({ battery: 'fixture-battery-6s', motor: 'fixture-motor-6s', powerBoard: 'fixture-pdb-6',
      flightController: 'fixture-fc-dshot-only', esc: 'fixture-esc-4in1-45a' })).toContain('warning:not-needed');
    const catalog = edit('fixture-fc-dshot-only', part => {
      if (part.slot === 'flightController') { part.specs.minCells = 2; part.specs.maxCells = 3; }
    });
    expect(ids({ flightController: 'fixture-fc-dshot-only', esc: 'fixture-esc-4in1-45a', powerBoard: null }, catalog))
      .toEqual(['error:battery-cells-vs-flightController']);
  });
});

describe('flight controller power', () => {
  it('needs an analog power module for an analog flight controller', () => {
    expect(ids({ powerBoard: null, esc: 'fixture-esc-4in1-45a' })).toEqual(['error:flight-controller-power']);
    expect(ids({ powerBoard: 'fixture-pm-only', esc: 'fixture-esc-4in1-45a' })).toEqual([]);
    const { findings } = run({ powerBoard: 'fixture-pdb-6', esc: 'fixture-esc-4in1-45a' });
    expect(findings[0]).toMatchObject({ ruleId: 'flight-controller-power', partIds: ['fixture-fc-px4', 'fixture-pdb-6'] });
    expect(findings[0].message).toBe('The Fixture PX4 flight controller takes its power and battery readings from an analog power module. Choose a power board that has one.');
  });

  it('asks how the flight controller is powered when the catalog does not say', () => {
    const catalog = edit('fixture-fc-px4', part => { if (part.slot === 'flightController') part.specs.powerInput = null; });
    expect(ids({}, catalog)).toEqual(['info:flight-controller-power']);
  });
});

describe('receivers and ports', () => {
  it('connects each receiver to the input that reads it', () => {
    expect(ids({ receiver: 'fixture-rx-sbus' })).toEqual([]);
    expect(ids({ receiver: 'fixture-rx-crsf' })).toEqual([]);
    const { findings } = run({ receiver: 'fixture-rx-pwm' });
    expect(findings).toMatchObject([{ ruleId: 'receiver-link', severity: 'error', partIds: ['fixture-rx-pwm'] }]);
    expect(findings[0].message).toBe('The Fixture PX4 flight controller cannot read the Fixture PWM receiver: the receiver sends PWM, and the flight controller reads SBUS, PPM, CRSF.');
  });

  const busy: Build = {
    receiver: 'fixture-rx-crsf', gnss: 'fixture-gnss-1w', companionComputer: 'fixture-computer-1eth',
    gimbalCamera: 'fixture-gimbal', lidar: 'fixture-lidar-3d',
  };

  it('moves the gimbal to a serial port when the LiDAR takes the only Ethernet port', () => {
    // Three serial ports: the SBUS receiver uses the RC input, so the gimbal gets the third one.
    expect(ids({ ...busy, receiver: 'fixture-rx-sbus' })).toEqual([]);
  });

  it('reports the part that is left without a port', () => {
    // A CRSF receiver takes the third serial port: the gimbal and the LiDAR now want one Ethernet port.
    const { findings } = run(busy);
    expect(findings.map(f => `${f.severity}:${f.ruleId}`)).toEqual(['warning:lidar-link']);
    expect(findings[0].message).toBe('The Fixture computer with one Ethernet port has no free port left for the Fixture 3D LiDAR.');
  });

  it('needs a companion computer for a 3D point cloud', () => {
    const { findings } = run({ lidar: 'fixture-lidar-3d' });
    expect(findings).toMatchObject([{ ruleId: 'lidar-link', severity: 'warning', partIds: ['fixture-lidar-3d'] }]);
    expect(findings[0].message).toBe('The Fixture 3D LiDAR sends a 3D point cloud that only a companion computer can process. Add one.');
  });

  it('reports a port count the catalog does not know only when a part depends on it', () => {
    const catalog = edit('fixture-lidar-3d', part => { if (part.slot === 'lidar') part.specs.links = ['serial']; });
    expect(ids({ lidar: 'fixture-lidar-3d', companionComputer: 'fixture-computer-unknown-power' }, catalog))
      .toEqual(['info:unknown-ports', 'info:unknown-power']);
    expect(ids({ companionComputer: 'fixture-computer-unknown-power' }, catalog)).toEqual(['info:unknown-power']);
  });
});

describe('battery voltage for parts that run straight from it', () => {
  it('checks the full and the nominal voltage against the part\'s range', () => {
    expect(ids({ gimbalCamera: 'fixture-gimbal' })).toEqual([]);
    const high = edit('fixture-gimbal', part => { (part.specs as Record<string, unknown>).inputVoltageV = '11-16.5'; });
    const over = run({ gimbalCamera: 'fixture-gimbal', battery: 'fixture-battery-6s', motor: 'fixture-motor-6s' }, high)
      .findings.find(f => f.ruleId === 'supply-voltage');
    expect(over?.message).toBe('The Fixture gimbal works on 11–16.5 V, but the Fixture 6S 5000 mAh battery reaches 25.2 V when full.');
    const low = edit('fixture-gimbal', part => { (part.specs as Record<string, unknown>).inputVoltageV = '15-25'; });
    expect(run({ gimbalCamera: 'fixture-gimbal' }, low).findings[0].message)
      .toBe('The Fixture gimbal works on 15–25 V, but the Fixture 4S 5000 mAh battery gives only 14.8 V.');
  });
});

describe('order does not matter', () => {
  function shuffled<T>(items: T[], seed: number): T[] {
    const copy = [...items];
    let state = seed;
    for (let i = copy.length - 1; i > 0; i--) {
      state = (state * 1103515245 + 12345) % 2147483648;
      const j = state % (i + 1);
      [copy[i], copy[j]] = [copy[j], copy[i]];
    }
    return copy;
  }

  it('gives the same result for every order of the catalog and of the build', () => {
    const builds: Build[] = [
      {}, { receiver: 'fixture-rx-crsf', gnss: 'fixture-gnss-1w', companionComputer: 'fixture-computer-1eth',
        gimbalCamera: 'fixture-gimbal', lidar: 'fixture-lidar-3d' },
      { powerBoard: null }, { esc: 'fixture-esc-4in1-45a', flightController: 'fixture-fc-dshot-only' },
    ];
    for (const changes of builds) {
      const expected = run(changes);
      for (let seed = 1; seed <= 20; seed++) {
        const catalog = { ...fixtureCatalog, parts: shuffled(fixtureCatalog.parts, seed) };
        const build = Object.fromEntries(shuffled(Object.entries({ ...good, ...changes }), seed));
        expect(evaluate(build, catalog)).toEqual(expected);
      }
    }
  });

  it('finds the assignment a first-come, first-served pick would miss', () => {
    // Need A can use port 1 or 2, need B only port 1. Taking port 1 for A first would strand B.
    const part = fixtureCatalog.parts[0];
    const host = { ...part, slot: 'companionComputer' } as Part;
    const message = { template: '', args: [] };
    const need = (kinds: ('serial' | 'ethernet')[]): Need => ({
      part, ruleId: 'x', severity: 'warning', units: 1, missing: message, full: message,
      options: kinds.map(kind => ({ kind, host: 'companionComputer' as const })),
    });
    const ports: Offer[] = [{ part: host, kind: 'ethernet', tags: 'any', count: 1 }, { part: host, kind: 'serial', tags: 'any', count: 1 }];
    expect(solve([need(['ethernet', 'serial']), need(['ethernet'])], ports).unmet).toEqual([0, 0]);
    expect(solve([need(['ethernet']), need(['ethernet'])], ports).unmet).toEqual([0, 1]);
  });
});
