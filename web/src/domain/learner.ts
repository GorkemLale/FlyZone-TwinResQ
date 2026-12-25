/**
 * What counts as a learner's name and school number: one set of rules for the registration page and the server
 * (netlify/functions/lib/classroom.ts). The game has the same ones in Learner.cs.
 */
export const NAME_LIMIT = 30, NUMBER_LIMIT = 10, CODE_LIMIT = 60;

/** The name without spare spaces; null when it is none. */
export function readName(value: unknown): string | null {
  if (typeof value !== 'string') return null;
  const name = value.normalize('NFC').trim().replace(/\s+/g, ' ');
  return name.length >= 2 && name.length <= NAME_LIMIT && /^\p{L}[\p{L}\p{M} .'’-]*$/u.test(name) ? name : null;
}

/** The school number in Western digits; null when it is none. An Arabic keyboard types ٠-٩. */
export function readNumber(value: unknown): string | null {
  if (typeof value !== 'string') return null;
  const number = value.trim().replace(/[٠-٩]/g, digit => String(digit.charCodeAt(0) - 0x660));
  return number.length <= NUMBER_LIMIT && /^[0-9]+$/.test(number) ? number : null;
}
