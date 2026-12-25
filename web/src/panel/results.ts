import survey from '../../../data/survey/questions.json';
import type { Lang } from '../i18n';

export type Words = Readonly<Record<Lang, string>>;

export interface Question {
  id: string;
  text: Words;
  /** None for a statement to rate on the scale. */
  choices?: { id: string; text: Words }[];
}

/** The answers of one learner, without a name: question id → "1" to "5", or the id of the choice. */
export interface Sheet {
  day: string;
  answers: Readonly<Record<string, string>>;
}

export const QUESTIONS: readonly Question[] = survey.questions;
/** "Not at all" to "Yes, a lot". */
export const SCALE: Readonly<Record<Lang, readonly string[]>> = survey.scale;

/** How many picked each option, in the order the game shows them. */
export function counts(sheets: readonly Sheet[], { id, choices }: Question): number[] {
  const options = choices?.map(choice => choice.id) ?? SCALE.en.map((_, i) => String(i + 1));
  return options.map(option => sheets.filter(sheet => sheet.answers[id] === option).length);
}

export const total = (numbers: readonly number[]) => numbers.reduce((sum, n) => sum + n, 0);

/** The mean of the ratings, 1 to 5; null before the first answer. */
export function average(ratings: readonly number[]) {
  const all = total(ratings);
  return all ? total(ratings.map((n, i) => n * (i + 1))) / all : null;
}

/**
 * Where the parts of the rating bars lie, in percent of the width. The bars share one middle, the centre of "so-so", so
 * more yes reaches further to one side and more no to the other.
 */
export function centred(rows: readonly (readonly number[])[]) {
  const shares = rows.map(row => row.map(n => n / (total(row) || 1)));
  const no = shares.map(s => s[0] + s[1] + s[2] / 2), yes = shares.map(s => s[2] / 2 + s[3] + s[4]);
  const widest = Math.max(0, ...no), width = widest + Math.max(0, ...yes) || 1;
  return {
    middle: 100 * widest / width,
    bars: shares.map((s, i) => ({ start: 100 * (widest - no[i]) / width, parts: s.map(share => 100 * share / width) })),
  };
}

/** One row for each learner. Excel separates columns by the language of the computer, and needs the mark for UTF-8. */
export function csv(sheets: readonly Sheet[], lang: Lang, day: string) {
  const separator = lang === 'en' ? ',' : ';';
  const cell = (text: string) => /[",;\n]/.test(text) ? `"${text.replaceAll('"', '""')}"` : text;
  const shown = (sheet: Sheet, { id, choices }: Question) =>
    choices?.find(choice => choice.id === sheet.answers[id])?.text[lang] ?? (choices ? '' : sheet.answers[id] ?? '');
  const rows = [[day, ...QUESTIONS.map(q => q.text[lang])], ...sheets.map(sheet => [sheet.day, ...QUESTIONS.map(q => shown(sheet, q))])];
  return '\uFEFF' + rows.map(row => row.map(cell).join(separator) + '\r\n').join('');
}
