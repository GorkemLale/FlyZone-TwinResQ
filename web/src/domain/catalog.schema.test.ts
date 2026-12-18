import { describe, expect, it } from 'vitest';
import Ajv2020 from 'ajv/dist/2020';
import addFormats from 'ajv-formats';
import schema from '../../../data/parts/catalog.schema.json';
import realCatalog from '../../../data/parts/catalog.json';
import { fixtureCatalog } from '../test/fixtures';
import { MISSION_SLOTS } from './types';
import type { Catalog } from './types';

const ajv = new Ajv2020({ allErrors: true, strict: false });
addFormats(ajv);
const validate = ajv.compile(schema);

function errorsOf(data: unknown): string {
  return validate(data) ? '' : ajv.errorsText(validate.errors);
}

describe('parts catalog schema', () => {
  it('accepts data/parts/catalog.json', () => {
    expect(errorsOf(realCatalog)).toBe('');
  });

  it('accepts the test fixture catalog', () => {
    expect(errorsOf(fixtureCatalog)).toBe('');
  });

  it('rejects a part without a source', () => {
    const bad = structuredClone(fixtureCatalog) as unknown as { parts: Record<string, unknown>[] };
    delete bad.parts[0].source;
    expect(errorsOf(bad)).not.toBe('');
  });

  it('rejects a part with an unknown slot', () => {
    const bad = structuredClone(fixtureCatalog) as unknown as { parts: Record<string, unknown>[] };
    bad.parts[0].slot = 'rotor';
    expect(errorsOf(bad)).not.toBe('');
  });

  it('rejects motor specs on a frame', () => {
    const bad: Catalog = structuredClone(fixtureCatalog);
    const frame = bad.parts.find((p) => p.slot === 'frame')!;
    (frame as { specs: unknown }).specs = { kv: 700, minCells: 3, maxCells: 4, maxCurrentA: 20, maxThrustG: 1500 };
    expect(errorsOf(bad)).not.toBe('');
  });

  it('requires powerW on a mission part and checks dimensions', () => {
    const bad = structuredClone(fixtureCatalog) as unknown as { parts: Record<string, unknown>[] };
    const lidar = bad.parts.find((p) => p.slot === 'lidar')!;
    lidar.specs = {};
    expect(errorsOf(bad)).not.toBe('');
    const badSize = structuredClone(fixtureCatalog) as unknown as { parts: Record<string, unknown>[] };
    badSize.parts.find((p) => p.slot === 'lidar')!.dimensionsMm = { lengthMm: 70, widthMm: 70 };
    expect(errorsOf(badSize)).not.toBe('');
  });

  it('gives every real mission part dimensions and explains each unknown value', () => {
    const missing = (realCatalog as unknown as Catalog).parts
      .filter((p) => (MISSION_SLOTS as readonly string[]).includes(p.slot))
      .filter((p) => {
        const unknown = p.massG === null || Object.values(p.specs).includes(null) ||
          !p.dimensionsMm || Object.values(p.dimensionsMm).includes(null);
        return !p.dimensionsMm || (unknown && !p.notes?.includes('TODO(human)'));
      })
      .map((p) => p.id);
    expect(missing).toEqual([]);
  });

  it('has unique part ids and reference builds that point at existing parts of the right slot', () => {
    for (const cat of [realCatalog as unknown as Catalog, fixtureCatalog]) {
      const ids = cat.parts.map((p) => p.id);
      expect(new Set(ids).size).toBe(ids.length);
      for (const build of cat.referenceBuilds) {
        for (const [slot, id] of Object.entries(build.slots)) {
          if (!id) continue;
          const part = cat.parts.find((p) => p.id === id);
          expect(part, `${build.id}.${slot} -> ${id}`).toBeDefined();
          expect(part!.slot).toBe(slot);
        }
      }
    }
  });

  it('gives every real part a unique game name that hides the real brand and model', () => {
    const parts = (realCatalog as unknown as Catalog).parts;
    const leaks = parts
      .filter((p) => {
        const game = (p.gameName ?? '').toLowerCase();
        return !game || !p.gameBrand ||
          game.includes(p.manufacturer.toLowerCase()) || game.includes(p.name.toLowerCase());
      })
      .map((p) => p.id);
    expect(leaks).toEqual([]);
    const names = parts.map((p) => p.gameName);
    expect(new Set(names).size).toBe(names.length);
  });
});
