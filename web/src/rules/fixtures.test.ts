/// <reference types="node" />
import { readFileSync, readdirSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { expect, it } from 'vitest';
import catalog from '../../../data/parts/catalog.json';
import type { Build, Catalog } from '../domain/types';
import { evaluate } from './evaluate';
import { fill } from './template';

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
  const evaluation = evaluate(fixture.build, parts);
  for (const f of evaluation.findings) expect(fill(f.template, f.args)).toBe(f.message);
  // The shared fixtures (also read by the Unity engine) hold the message, not the template.
  const findings = evaluation.findings.map(({ template: _template, args: _args, ...shared }) => shared);
  const { metrics } = evaluation;
  const rounded = Object.entries(metrics).map(([key, value]) =>
    [key, value === null ? null : Number(value.toFixed(3))]);
  const actual = { findings, metrics: Object.fromEntries(rounded) };
  if (process.env.UPDATE_RULES === '1') {
    writeFileSync(path, JSON.stringify({ ...fixture, expected: actual }, null, 2) + '\n');
  } else {
    expect(actual).toEqual(fixture.expected);
  }
});
