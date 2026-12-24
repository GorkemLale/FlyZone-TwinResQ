import { describe, expect, it } from 'vitest';
import { cellRange, motorLoad } from './checks';
import { REQUIRED_SLOTS } from '../domain/types';
import type { Build, Catalog, ThrottleRow } from '../domain/types';
import { fixtureCatalog } from '../test/fixtures';
import { evaluate } from './index';

const good = fixtureCatalog.referenceBuilds[0].slots;
function run(changes: Build = {}, catalog = fixtureCatalog) {
  return evaluate({ ...good, ...changes }, catalog);
}

it('accepts the compatible build and calculates all metrics', () => {
  const { findings, metrics } = run();
  expect(findings).toEqual([]);
  expect(metrics.allUpWeightG).toBeCloseTo(1720); // includes the 20 g power module
  expect(metrics.totalMaxThrustG).toBeCloseTo(6000);
  expect(metrics.thrustToWeight).toBeCloseTo(3.48837, 4);
  expect(metrics.hoverThrottle).toBeCloseTo(0.28667, 4);
  expect(metrics.flightTimeMin).toBeCloseTo(15);
  expect(metrics.payloadPowerW).toBe(0);
});

it('replaces four 25 g ESCs with one 15 g board', () => {
  // The board shares the battery itself: a plain 15 g power module replaces the 20 g one with a PDB.
  const result = run({ esc: 'fixture-esc-4in1-45a', powerBoard: 'fixture-pm-only' });
  expect(result.findings).toEqual([]);
  expect(result.metrics.allUpWeightG).toBeCloseTo(1630);
});

describe('a 4-in-1 ESC and a distribution board', () => {
  const clash = (build: Build, catalog = fixtureCatalog) =>
    run(build, catalog).findings.filter(f => f.ruleId === 'esc-board-clash');

  it('cannot be fitted together', () => {
    for (const board of ['fixture-pm-pdb', 'fixture-pdb-6']) {
      const findings = run({ esc: 'fixture-esc-4in1-45a', powerBoard: board }).findings;
      expect(findings[0]).toMatchObject({
        ruleId: 'esc-board-clash', severity: 'error', slots: ['esc', 'powerBoard'], partIds: ['fixture-esc-4in1-45a', board],
      });
      expect(findings.some(f => f.ruleId === 'not-needed'), 'a board that cannot go on is not also "not needed"').toBe(false);
    }
  });

  it('leaves single ESCs on a distribution board and a 4-in-1 behind a plain power module alone', () => {
    expect(clash({})).toEqual([]);
    expect(clash({ esc: 'fixture-esc-4in1-45a', powerBoard: 'fixture-pm-only' })).toEqual([]);
    expect(clash({ esc: 'fixture-esc-4in1-45a', powerBoard: null })).toEqual([]);
  });

  it('counts a board whose number of outputs is unknown as one that has some', () => {
    const catalog = structuredClone(fixtureCatalog);
    const board = catalog.parts.find(p => p.id === 'fixture-pm-pdb');
    if (board?.slot !== 'powerBoard') throw new Error('Expected the fixture board');
    board.specs.escOutputs = null;
    expect(clash({ esc: 'fixture-esc-4in1-45a', powerBoard: 'fixture-pm-pdb' }, catalog)).toHaveLength(1);
  });
});

it('reports only required slots in order for an empty build', () => {
  const { findings, metrics } = evaluate({}, fixtureCatalog);
  expect(findings.map(f => [f.ruleId, f.severity, ...f.slots])).toEqual(
    REQUIRED_SLOTS.map(slot => ['missing-slot', 'error', slot]));
  expect(Object.values(metrics)).toEqual([null, null, null, null, null, 0]); // no mission parts: 0 W
});

it('checks both upper cell limits and names the parts', () => {
  const { findings } = run({ battery: 'fixture-battery-6s', esc: 'fixture-esc-12a-pwm' });
  expect(findings.slice(0, 2)).toMatchObject([
    { ruleId: 'battery-cells-vs-motor', severity: 'error', partIds: ['fixture-battery-6s', good.motor] },
    { ruleId: 'battery-cells-vs-esc', severity: 'error', partIds: ['fixture-battery-6s', 'fixture-esc-12a-pwm'] },
  ]);
  expect(findings[0].message).toMatch(/Fixture 6S 5000 mAh.*6 cells.*Fixture 4S motor.*3–4 cells/);
});

it('checks the lower motor cell limit', () => {
  expect(run({ motor: 'fixture-motor-6s' }).findings[0]).toMatchObject({
    ruleId: 'battery-cells-vs-motor', severity: 'error',
  });
});

it.each([[19, 'error'], [20, 'warning'], [23, 'warning'], [24, undefined]] as const)(
  'checks %i A against a 20 A motor', (rating, severity) => {
    const catalog = structuredClone(fixtureCatalog);
    const esc = catalog.parts.find(part => part.slot === 'esc')!;
    esc.specs.continuousCurrentA = rating;
    expect(run({}, catalog).findings.find(f => f.ruleId === 'esc-current')?.severity).toBe(severity);
  });

describe('the current a motor draws at full throttle', () => {
  // The fixture motor lifts 1500 g at most and its own limit is 20 A. The good build has a 12-inch propeller, a 4S
  // battery and an ESC for 2–6S.
  const row = (cells: number, propIn: number, currentA: number, thrustG: number) => ({ cells, propIn, currentA, thrustG });
  const table = [row(3, 12, 10, 900), row(3, 13, 12, 1000), row(4, 11, 13, 1200), row(4, 12, 15, 1500)];

  function catalogWith(fullThrottle: ThrottleRow[] | null, escRating = 30, cells: number | null = 4) {
    const catalog = structuredClone(fixtureCatalog);
    catalog.parts.find(part => part.slot === 'motor')!.specs.fullThrottle = fullThrottle;
    catalog.parts.find(part => part.slot === 'esc')!.specs.continuousCurrentA = escRating;
    catalog.parts.find(part => part.slot === 'battery')!.specs.cells = cells;
    return catalog;
  }
  function load(change: { cells?: number | null; propIn?: number; escMaxCells?: number; noProp?: boolean; noBattery?: boolean }) {
    const { parts } = catalogWith(table, 30, change.cells ?? null);
    const prop = parts.find(part => part.slot === 'propeller')!;
    const esc = parts.find(part => part.slot === 'esc')!;
    prop.specs.diameterIn = change.propIn ?? 12;
    if (change.escMaxCells) esc.specs.maxCells = change.escMaxCells;
    return motorLoad(parts.find(part => part.slot === 'motor')!, esc, change.noProp ? undefined : prop,
      change.noBattery ? undefined : parts.find(part => part.slot === 'battery')!);
  }

  it.each([
    [4, 12, 15], // measured just so
    [4, 10, 13], // no more than the 11-inch propeller
    [3, 12, 10],
    [3, 13, 12],
    [2, 12, 6.67], // on fewer cells less, in proportion to the voltage
  ])('on %iS with a %i-inch propeller is at most %f A', (cells, propIn, amps) => {
    expect(load({ cells, propIn })).toEqual({ amps, biggestTested: null });
  });

  it('is the motor\'s own limit with a bigger propeller than was tested, or on more cells', () => {
    expect(load({ cells: 4, propIn: 13 })).toEqual({ amps: 20, biggestTested: table[3] });
    expect(load({ cells: 3, propIn: 14 })).toEqual({ amps: 20, biggestTested: table[1] });
    expect(load({ cells: 6 })).toEqual({ amps: 20, biggestTested: null });
  });

  it('takes the row of the highest thrust for what is not chosen yet, on a battery the ESC takes', () => {
    expect(load({ noBattery: true, noProp: true }).amps).toBe(15);
    expect(load({ cells: null, noProp: true }).amps, 'a battery of unknown size').toBe(15);
    expect(load({ noBattery: true, noProp: true, escMaxCells: 3 }).amps).toBe(10);
    expect(load({ noBattery: true, propIn: 10 }).amps).toBe(13);
  });

  const escVerdict = (catalog: Catalog) => run({}, catalog).findings.find(f => f.ruleId === 'esc-current')?.severity;
  it.each([[14, 'error'], [15, 'warning'], [17, 'warning'], [18, undefined]] as const)(
    'holds a %i A ESC against the 15 A the maker measured, not against the limit', (rating, severity) => {
      expect(escVerdict(catalogWith(table, rating))).toBe(severity);
    });
  it.each([[19, 'error'], [23, 'warning'], [24, undefined]] as const)(
    'holds a %i A ESC against the limit when nothing was measured', (rating, severity) => {
      expect(escVerdict(catalogWith(null, rating))).toBe(severity);
    });

  it('warns about a propeller bigger than any the maker tested', () => {
    const { findings } = run({}, catalogWith([row(4, 10, 12, 1500)], 24));
    expect(findings).toMatchObject([
      { ruleId: 'motor-propeller', severity: 'warning', slots: ['motor', 'propeller'], partIds: ['fixture-motor-4s', 'fixture-prop-12'] },
    ]);
    expect(findings[0].message).toBe('The maker tested the Fixture 4S motor on 4 cells with propellers of up to 10 inches. '
      + 'The Fixture 12x4.5 propeller is bigger, so the motor draws more current and can overheat. Choose a smaller propeller.');
  });
});

describe('an ESC and a motor that no battery suits', () => {
  const pair = (motor: [number, number], esc: [number, number]) => {
    const catalog = structuredClone(fixtureCatalog);
    Object.assign(catalog.parts.find(part => part.slot === 'motor')!.specs, { minCells: motor[0], maxCells: motor[1] });
    Object.assign(catalog.parts.find(part => part.slot === 'esc')!.specs, { minCells: esc[0], maxCells: esc[1] });
    return run({ battery: null }, catalog).findings.filter(f => f.ruleId === 'esc-cells-vs-motor');
  };

  it('is an error at once, before a battery is chosen', () => {
    expect(pair([4, 8], [2, 3])).toMatchObject([{ severity: 'error', slots: ['esc', 'motor'], partIds: ['fixture-esc-30a', 'fixture-motor-4s'],
      message: 'The Fixture 4S motor needs at least 4 cells, but the Fixture 30 A ESC takes at most 3. No battery suits both.' }]);
    expect(pair([2, 2], [3, 6])).toMatchObject([
      { message: 'The Fixture 30 A ESC needs at least 3 cells, but the Fixture 4S motor takes at most 2. No battery suits both.' }]);
  });

  it('says nothing when one battery does', () => {
    expect(pair([4, 8], [2, 4])).toEqual([]);
  });
});

it('rejects oversized propellers and incompatible protocols', () => {
  expect(run({
    propeller: 'fixture-prop-15', esc: 'fixture-esc-12a-pwm', flightController: 'fixture-fc-dshot-only',
  }).findings).toMatchObject([
    { ruleId: 'esc-current', severity: 'error' },
    { ruleId: 'propeller-diameter', severity: 'error' },
    { ruleId: 'esc-protocol', severity: 'error' },
  ]);
});

it.each([[1.49, 'error'], [1.5, 'warning'], [1.99, 'warning'], [2, undefined]] as const)(
  'checks a thrust-to-weight ratio of %f', (ratio, severity) => {
    const catalog = structuredClone(fixtureCatalog);
    const motor = catalog.parts.find(part => part.slot === 'motor')!;
    motor.specs.maxThrustG = ratio * 1720 / 4;
    expect(run({}, catalog).findings.find(f => f.ruleId === 'thrust-to-weight')?.severity).toBe(severity);
  });

it('reports missing motor data without guessing any metrics', () => {
  const { findings, metrics } = run({ motor: 'fixture-motor-unknown' });
  expect(findings.map(f => f.ruleId)).toEqual([
    'battery-cells-vs-motor', 'esc-current', 'power-board-current', 'unknown-mass', 'unknown-thrust', 'hover-current',
  ]);
  expect(findings.every(f => f.severity === 'info')).toBe(true);
  expect(findings[3].message).toContain('Fixture motor with unknown specs');
  expect(Object.values(metrics)).toEqual([null, null, null, null, null, 0]); // no mission parts: 0 W
});

it('keeps independent metrics when battery, frame and ESC data are unknown', () => {
  const catalog = structuredClone(fixtureCatalog);
  const battery = catalog.parts.find(part => part.slot === 'battery')!;
  battery.specs.capacityMah = null;
  battery.specs.cells = null;
  catalog.parts.find(part => part.slot === 'frame')!.specs.maxPropIn = null;
  catalog.parts.find(part => part.slot === 'esc')!.specs.protocols = [];
  const { findings, metrics } = run({}, catalog);
  expect(findings.map(f => f.ruleId)).toEqual([
    'battery-cells-vs-motor', 'battery-cells-vs-esc', 'battery-cells-vs-powerBoard', 'propeller-diameter', 'esc-protocol',
    'battery-capacity',
  ]);
  expect(findings.every(f => f.severity === 'info')).toBe(true);
  expect(metrics).toEqual({ ...run().metrics, flightTimeMin: null });
});

it('sorts errors before warnings before info, preserving ties', () => {
  const catalog = structuredClone(fixtureCatalog);
  catalog.parts.find(part => part.slot === 'esc')!.specs.minCells = null;
  const changes = { motor: 'fixture-motor-6s', propeller: 'fixture-prop-15' };
  const result = run(changes, catalog);
  expect(result.findings.map(f => f.ruleId)).toEqual([
    'battery-cells-vs-motor', 'power-board-current', 'propeller-diameter', 'esc-current', 'battery-cells-vs-esc',
  ]);
  expect(run(changes, catalog)).toEqual(result);
});

it('counts an optional camera once and isolates unknown weight', () => {
  const catalog = structuredClone(fixtureCatalog);
  const camera = {
    id: 'fixture-camera', name: 'Fixture camera', slot: 'camera' as const,
    manufacturer: 'Fixture', source: 'https://example.com/fixtures/camera',
    massG: 50 as number | null, specs: {},
  };
  catalog.parts.push(camera);
  const build = { camera: camera.id };
  expect(run(build, catalog).metrics.allUpWeightG).toBeCloseTo(1770);
  camera.massG = null;
  const { findings, metrics } = run(build, catalog);
  expect(findings).toMatchObject([{ severity: 'info', partIds: [camera.id] }]);
  expect(metrics).toEqual({
    allUpWeightG: null, totalMaxThrustG: 6000, thrustToWeight: null, hoverThrottle: null, flightTimeMin: 15,
    payloadPowerW: 0,
  });
});

it('adds a mission part\'s mass and power draw without new compatibility findings', () => {
  const { findings, metrics } = run({ lidar: 'fixture-lidar-10w', gnss: 'fixture-gnss-1w' });
  expect(findings).toEqual([]);
  expect(metrics.allUpWeightG).toBeCloseTo(1720 + 200 + 30);
  expect(metrics.payloadPowerW).toBeCloseTo(11);
  // 11 W from a 4S LiPo (4 × 3.7 V) is 0.743 A on top of the 16 A hover current.
  expect(metrics.flightTimeMin).toBeCloseTo((5 * 0.8) / (16 + 11 / 14.8) * 60, 4);
});

it('reports unknown mission power and leaves flight time unknown', () => {
  const { findings, metrics } = run({ companionComputer: 'fixture-computer-unknown-power' });
  expect(findings.filter(f => f.ruleId === 'unknown-power')).toMatchObject([
    { ruleId: 'unknown-power', severity: 'info', partIds: ['fixture-computer-unknown-power'] },
  ]);
  expect(metrics.payloadPowerW).toBeNull();
  expect(metrics.flightTimeMin).toBeNull();
  expect(metrics.allUpWeightG).toBeCloseTo(1770);
});

it('needs the pack voltage to include mission power in flight time', () => {
  const catalog = structuredClone(fixtureCatalog);
  const battery = catalog.parts.find(part => part.id === 'fixture-battery-4s')!;
  if (battery.slot !== 'battery') throw new Error('fixture battery missing');
  battery.specs.chemistry = null;
  const { findings, metrics } = run({ lidar: 'fixture-lidar-10w' }, catalog);
  expect(findings).toMatchObject([{ ruleId: 'pack-voltage', severity: 'info', partIds: ['fixture-battery-4s'] }]);
  expect(metrics.flightTimeMin).toBeNull();
  expect(run({}, catalog).metrics.flightTimeMin).toBeCloseTo(15);
});

it('cellRange collapses an equal range to one number', () => {
  expect(cellRange(4, 4)).toBe('4');
  expect(cellRange(3, 6)).toBe('3–6');
});
