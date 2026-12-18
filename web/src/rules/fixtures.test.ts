/// <reference types="node" />
import { readFileSync, readdirSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { expect, it } from 'vitest';
import catalog from '../../../data/parts/catalog.json';
import type { Build, Catalog } from '../domain/types';
import { evaluate } from './evaluate';

const directory = '../data/parts/fixtures/rules';
const files = readdirSync(directory).filter(name => name.endsWith('.json'));

it.each(files)('matches shared rules fixture %s', name => {
  const path = join(directory, name);
  const fixture: { build: Build; unknownPowerPartId?: string; expected: unknown } =
    JSON.parse(readFileSync(path, 'utf8'));
  const parts = structuredClone(catalog) as Catalog;
  if (fixture.unknownPowerPartId) {
    const part = parts.parts.find(p => p.id === fixture.unknownPowerPartId);
    if (!part || !('powerW' in part.specs)) throw new Error('Expected a mission part');
    part.specs.powerW = null;
  }
  const { findings, metrics } = evaluate(fixture.build, parts);
  const rounded = Object.entries(metrics).map(([key, value]) =>
    [key, value === null ? null : Number(value.toFixed(3))]);
  const actual = { findings, metrics: Object.fromEntries(rounded) };
  if (process.env.UPDATE_RULES === '1') {
    writeFileSync(path, JSON.stringify({ ...fixture, expected: actual }, null, 2) + '\n');
  } else {
    expect(actual).toEqual(fixture.expected);
  }
});
