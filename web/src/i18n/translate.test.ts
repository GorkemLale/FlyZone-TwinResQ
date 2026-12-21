/// <reference types="node" />
import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import catalogJson from '../../../data/parts/catalog.json';
import { MISSION_SLOTS } from '../domain/types';
import type { Build, Catalog, Finding } from '../domain/types';
import { evaluate, fill, placeholders } from '../rules';
import { fixtureCatalog } from '../test/fixtures';
import { formatSpecs } from '../ui/format';
import { ar, arSpecs, missing, tr, translators, trSpecs } from '.';

const catalog = catalogJson as Catalog;
const { tr: turkish, en: english, ar: arabic } = translators;

/** Findings for an empty build, each reference build, and every single-part swap of it. */
function sweep(source: Catalog): Finding[] {
  const builds: Build[] = [{}];
  for (const reference of source.referenceBuilds) {
    builds.push(reference.slots);
    for (const part of source.parts) builds.push({ ...reference.slots, [part.slot]: part.id });
  }
  return builds.flatMap(build => evaluate(build, source).findings);
}

describe('number formatting', () => {
  it('uses a decimal comma, a thousands dot and the percent sign in front in Turkish', () => {
    expect(turkish.plain(4.5)).toBe('4,5');
    expect(turkish.fixed(3.531, 2)).toBe('3,53');
    expect(turkish.grouped(1700)).toBe('1.700');
    expect(turkish.t('{0}%', 28)).toBe('%28');
    expect(turkish.t('{0} min', turkish.fixed(15, 1))).toBe('15,0 dk');
  });

  it('keeps the English formats', () => {
    expect(english.plain(4.5)).toBe('4.5');
    expect(english.fixed(3.531, 2)).toBe('3.53');
    expect(english.grouped(1700)).toBe('1,700');
    expect(english.t('{0}%', 28)).toBe('28%');
  });

  it('uses the digits 0-9 and a decimal point in Arabic, and keeps names and units in their own direction', () => {
    expect(arabic.plain(4.5)).toBe('4.5');
    expect(arabic.fixed(3.531, 2)).toBe('3.53');
    expect(arabic.grouped(1700)).toBe('1,700');
    expect(arabic.t('{0}%', 28)).toBe('28%');
    expect(arabic.isolate('5,000 mAh')).toBe('\u20685,000 mAh\u2069');
    expect(arabic.t('Add {0}', 'Pixhawk 6C')).toBe('أضف \u2068Pixhawk 6C\u2069');
    expect(english.isolate('5,000 mAh')).toBe('5,000 mAh');
    expect(turkish.isolate('5.000 mAh')).toBe('5.000 mAh');
  });

  it('fills placeholders like the Unity engine', () => {
    expect(fill('{0} is {1:F2}, not {2}', ['A', 1.5, 2])).toBe('A is 1.50, not 2');
    expect(fill('{0:F1} and {1}', [2.24, 0.5], ',')).toBe('2,2 and 0,5');
    expect(fill('{3} stays', ['a'])).toBe('{3} stays');
  });
});

describe.each([
  { name: 'Turkish', table: tr as Readonly<Record<string, string>>, specs: trSpecs, i18n: turkish },
  { name: 'Arabic', table: ar as Readonly<Record<string, string>>, specs: arSpecs, i18n: arabic },
])('$name table', ({ table, specs, i18n }) => {
  it('keeps every placeholder of the English text', () => {
    const changed = Object.entries(table).filter(([en, text]) => placeholders(en).join() !== placeholders(text).join());
    expect(changed).toEqual([]);
  });

  it('translates every message the rules engine can write', () => {
    // Every rules message is a quoted sentence; the missing-slot ones are built per slot.
    const source = ['checks.ts', 'evaluate.ts'].map(name => readFileSync(`src/rules/${name}`, 'utf8')).join('\n');
    const quoted = [...source.matchAll(/'([^'\n]* [^'\n]*\.)'/g)].map(match => match[1]);
    expect(quoted.length).toBeGreaterThan(15);
    const missingSlot = evaluate({}, catalog).findings.map(finding => finding.template);
    expect([...quoted, ...missingSlot].filter(template => !(template in table))).toEqual([]);
  });

  it('shows every finding of the real and test catalogs', () => {
    missing.clear();
    for (const finding of [...sweep(catalog), ...sweep(fixtureCatalog)]) i18n.data(finding.template, finding.args);
    expect([...missing]).toEqual([]);
  });

  it('names every spec and reference build the catalog shows', () => {
    missing.clear();
    for (const part of catalog.parts) formatSpecs(i18n, part);
    for (const reference of catalog.referenceBuilds) i18n.data(reference.name);
    expect([...missing]).toEqual([]);
    const listed = catalog.parts
      .filter(part => part.slot === 'camera' || part.slot === 'receiver' ||
        (MISSION_SLOTS as readonly string[]).includes(part.slot))
      .flatMap(part => Object.keys(part.specs))
      .filter(key => key !== 'powerW');
    expect(listed.filter(key => !(key in specs))).toEqual([]);
  });

  it('has the same entries as the other languages', () => {
    expect(Object.keys(table)).toEqual(Object.keys(tr));
    expect(Object.keys(specs)).toEqual(Object.keys(trSpecs));
    expect(Object.values(table).filter(text => !text.trim())).toEqual([]);
  });
});

describe('Arabic table', () => {
  it('is written in Arabic letters, apart from texts that are only numbers and units', () => {
    const latinOnly = Object.entries(ar).filter(([, text]) => !/[\u0600-\u06ff]/.test(text)).map(([en]) => en);
    expect(latinOnly).toEqual(['{0}%']);
  });
});

describe('Turkish findings', () => {
  it('writes Turkish findings with Turkish numbers', () => {
    const cells = evaluate({ ...fixtureCatalog.referenceBuilds[0].slots, battery: 'fixture-battery-6s' }, fixtureCatalog)
      .findings.find(finding => finding.ruleId === 'battery-cells-vs-motor');
    expect(cells && turkish.data(cells.template, cells.args))
      .toBe('Batarya (Fixture 6S 5000 mAh) 6 hücreli, ama Fixture 4S motor yalnızca 3–4 hücreyle çalışır.');
    const thrust = evaluate({ ...fixtureCatalog.referenceBuilds[0].slots, motor: 'fixture-motor-6s', battery: 'fixture-battery-6s', propeller: 'fixture-prop-15' }, fixtureCatalog)
      .findings.find(finding => finding.ruleId === 'thrust-to-weight');
    if (thrust) expect(turkish.data(thrust.template, thrust.args)).toMatch(/ağırlığının \d+,\d\d katı/);
  });
});

describe('English', () => {
  it('shows each finding exactly as the rules engine writes it', () => {
    for (const finding of [...sweep(catalog), ...sweep(fixtureCatalog)]) {
      expect(english.data(finding.template, finding.args)).toBe(finding.message);
    }
  });

  it('shows spec keys and reference names unchanged', () => {
    expect(english.spec('fovDeg')).toBe('fovDeg');
    expect(english.data('ZD550-class reference')).toBe('ZD550-class reference');
  });
});
