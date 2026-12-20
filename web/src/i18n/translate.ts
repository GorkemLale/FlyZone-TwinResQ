import { fill } from '../rules';
import type { TemplateArg } from '../rules';
import { ar, arSpecs } from './ar';
import { tr, trSpecs } from './tr';
import type { Key } from './tr';

export type Lang = 'tr' | 'en' | 'ar';
export const LANGS: readonly Lang[] = ['tr', 'en', 'ar'];
export const DEFAULT_LANG: Lang = 'tr';

/** Texts from data (rule templates, spec names, reference builds) with no translation yet. Tests keep it empty. */
export const missing = new Set<string>();

export interface Translator {
  readonly lang: Lang;
  readonly dir: 'ltr' | 'rtl';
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
  /** Keeps a name or a value with a unit ("5,000 mAh") in its own direction inside right-to-left text. */
  isolate(text: string): string;
}

type Table = Readonly<Record<string, string>>;
interface Rules {
  dir: 'ltr' | 'rtl';
  decimal: string;
  locale: string;
  /** None for English: the keys are the English texts. */
  texts?: Table;
  specs?: Table;
}

const RULES: Readonly<Record<Lang, Rules>> = {
  tr: { dir: 'ltr', decimal: ',', locale: 'tr-TR', texts: tr, specs: trSpecs },
  en: { dir: 'ltr', decimal: '.', locale: 'en-US' },
  ar: { dir: 'rtl', decimal: '.', locale: 'en-US', texts: ar, specs: arSpecs },
};

function create(lang: Lang): Translator {
  const { dir, decimal, locale, texts, specs } = RULES[lang];
  const lookup = (text: string, from: Table | undefined, tag = ''): string => {
    if (!from) return text;
    const found = from[text];
    if (found === undefined) missing.add(tag + text);
    return found ?? text;
  };
  // First-strong isolate … pop: the text inside takes its direction from its own first letter.
  const isolate = (text: string): string => (dir === 'rtl' ? `\u2068${text}\u2069` : text);
  const write = (text: string, args: readonly TemplateArg[]): string =>
    fill(lookup(text, texts), args.map(arg => (typeof arg === 'string' ? isolate(arg) : arg)), decimal);
  return {
    lang,
    dir,
    isolate,
    t: (text, ...args) => write(text, args),
    data: (text, args = []) => write(text, args),
    spec: key => lookup(key, specs, 'spec: '),
    plain: value => fill('{0}', [value], decimal),
    fixed: (value, digits) => fill(`{0:F${digits}}`, [value], decimal),
    grouped: value => value.toLocaleString(locale),
  };
}

export const translators: Readonly<Record<Lang, Translator>> = {
  tr: create('tr'),
  en: create('en'),
  ar: create('ar'),
};
