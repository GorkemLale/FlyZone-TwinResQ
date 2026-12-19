import { fill } from '../rules';
import type { TemplateArg } from '../rules';
import { tr, trSpecs } from './tr';
import type { Key } from './tr';

export type Lang = 'tr' | 'en';
export const DEFAULT_LANG: Lang = 'tr';

/** Texts from data (rule templates, spec names, reference builds) with no Turkish yet. Tests keep it empty. */
export const missing = new Set<string>();

export interface Translator {
  readonly lang: Lang;
  /** A fixed UI text, translated, with its "{0}" placeholders filled. */
  t(text: Key, ...args: TemplateArg[]): string;
  /** A text that comes from data, such as a rule template. Text without a translation stays English. */
  data(text: string, args?: readonly TemplateArg[]): string;
  /** The label for a catalog spec key ("fovDeg"). English shows the key itself. */
  spec(key: string): string;
  /** A number as it is, with the language's decimal sign: 4.5 → "4,5". */
  plain(value: number): string;
  /** A number with a fixed number of decimals (0–9): 3.531 → "3,53". */
  fixed(value: number, digits: number): string;
  /** A whole number with thousands separators: 1700 → "1.700". */
  grouped(value: number): string;
}

const table: Readonly<Record<string, string>> = tr;

function create(lang: Lang): Translator {
  const decimal = lang === 'tr' ? ',' : '.';
  const locale = lang === 'tr' ? 'tr-TR' : 'en-US';
  const lookup = (text: string, from: Readonly<Record<string, string>>, tag = ''): string => {
    if (lang === 'en') return text;
    const found = from[text];
    if (found === undefined) missing.add(tag + text);
    return found ?? text;
  };
  return {
    lang,
    t: (text, ...args) => fill(lookup(text, table), args, decimal),
    data: (text, args = []) => fill(lookup(text, table), args, decimal),
    spec: key => lookup(key, trSpecs, 'spec: '),
    plain: value => fill('{0}', [value], decimal),
    fixed: (value, digits) => fill(`{0:F${digits}}`, [value], decimal),
    grouped: value => value.toLocaleString(locale),
  };
}

export const translators: Readonly<Record<Lang, Translator>> = { tr: create('tr'), en: create('en') };
