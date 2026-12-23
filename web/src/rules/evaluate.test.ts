import { describe, expect, it } from 'vitest';
import { cellRange } from './checks';
import { REQUIRED_SLOTS } from '../domain/types';
import type { Build } from '../domain/types';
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
