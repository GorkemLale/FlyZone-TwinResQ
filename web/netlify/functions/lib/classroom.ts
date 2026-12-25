import { createHash, randomUUID, timingSafeEqual } from 'node:crypto';
import { CODE_LIMIT, readName, readNumber, westernDigits } from '../../../src/domain/learner';
import type { Ask } from './contract';
import type { Store } from './store';
import { sheets } from './survey';
import type { Sheet } from './survey';

/**
 * Who plays, and who asks the helper how much (#213). A learner is a school number with the name typed beside it: no account, no
 * password. Nothing here reaches the AI provider.
 */
export interface Learner {
  name: string;
  number: string;
}

export interface Classroom {
  code: string;
  /** The code as the teacher wrote it, to read out to the class. */
  written: string;
  /** Answers a day for one learner. */
  perDay: number;
}

/**
 * Everybody who has not signed in, on the website and in the game, shares one daily allowance: they can try the helper without
 * using up the learners' share. The records call them 'web', from the time when only the website had such visitors.
 */
export const VISITORS = 'web', VISITORS_PER_DAY = 100;
export const KEEP_DAYS = 30;
const DAY_MS = 86_400_000;

/** A whole number from 1 to max; anything else is a slip and gives the fallback. */
export function whole(value: string | undefined, fallback: number, max: number) {
  const wanted = /^\d{1,6}$/.test(value?.trim() ?? '') ? Number(value) : 0;
  return wanted >= 1 && wanted <= max ? wanted : fallback;
}

// However a learner types it: "turna 482", "TURNA-482", "TURNA-٤٨٢", with a Turkish ı or İ; "Ayşe K.", "ayse k".
function plain(value: string) {
  return westernDigits(value).normalize('NFKD').replace(/\p{M}/gu, '').replace(/ı/g, 'i').toLowerCase().replace(/[^\p{L}\p{N}]/gu, '');
}

function same(a: string, b: string) {
  const digest = (text: string) => createHash('sha256').update(text).digest();
  return timingSafeEqual(digest(a), digest(b));
}

/** The class set up in the environment; null when learners may ask without a name. */
export function classroom(env: Record<string, string | undefined>): Classroom | null {
  const code = plain(env.CLASS_CODE ?? '');
  return code ? { code, written: env.CLASS_CODE!.trim(), perDay: whole(env.CLASS_QUESTIONS_PER_DAY, 12, 1000) } : null;
}

export function knowsCode(code: unknown, room: Classroom) {
  return typeof code === 'string' && code.length <= CODE_LIMIT && same(plain(code), room.code);
}

/** The learner of a request, if the name and number are usable and the code is the class's. */
export function enrolled(value: unknown, room: Classroom): Learner | null {
  if (!value || typeof value !== 'object') return null;
  const typed = value as Record<string, unknown>;
  const name = readName(typed.name), number = readNumber(typed.number);
  return name && number && knowsCode(typed.code, room) ? { name, number } : null;
}

// Cloudflare's free allowance starts again at 00:00 UTC, so a learner's share does too.
const dayOf = (now: number) => new Date(now).toISOString().slice(0, 10);
const timeOf = (now: number) => new Date(now).toISOString().slice(11, 19).replaceAll(':', '');

/** How many answers this learner (or all visitors together) had today. */
export async function answeredToday(store: Store, who: string, now: number) {
  return (await store.keys(`asked/${dayOf(now)}/${who}/`)).filter(k => k.includes('-ok-')).length;
}

/**
 * One small record for each question. What the teacher's table needs is in the key, so counting reads no values and two
 * questions at the same moment cannot overwrite each other.
 */
export async function record(store: Store, learner: Learner | null, ask: Ask | 'web', answered: boolean, now: number) {
  if (learner) await keepName(store, learner);
  await store.write(`asked/${dayOf(now)}/${learner?.number ?? VISITORS}/${timeOf(now)}-${ask}-${answered ? 'ok' : 'no'}-${randomUUID().slice(0, 8)}`, 1);
}

/** The learner has registered on the website, or has typed the name card of the game. */
export async function signIn(store: Store, learner: Learner, now: number, from: 'web' | 'game') {
  await keepName(store, learner);
  await store.write(`joined/${dayOf(now)}/${learner.number}/${timeOf(now)}${from === 'web' ? '-web' : ''}`, 1);
}

// Written before the entry it belongs to: when the second one fails, the panel has no row without a name. Two names for one
// number are both kept: the teacher sees when somebody types the number of another learner. "ayse k" is Ayşe K. again.
async function keepName(store: Store, learner: Learner) {
  const names = await namesOf(store, learner.number);
  if (names.length < 5 && !names.some(name => plain(name) === plain(learner.name))) await store.write(`learner/${learner.number}`, [...names, learner.name]);
}

async function namesOf(store: Store, number: string) {
  const names = await store.read(`learner/${number}`);
  return Array.isArray(names) ? names.filter((n): n is string => typeof n === 'string') : [];
}

export interface Row {
  number: string;
  names: string[];
  /** Has signed in to the game; false for a learner who has only registered on the website. */
  played: boolean;
  today: number;
  total: number;
  /** Questions that got no answer; they do not count as part of the daily share. */
  unanswered: number;
  /** Empty for a learner who has not asked yet. */
  most: string;
  /** The last sign-in or question, as an ISO time. */
  last: string;
}

export interface Report {
  code: string;
  perDay: number;
  webPerDay: number;
  keepDays: number;
  learners: Row[];
  web: { today: number; total: number };
  survey: Sheet[];
}

/** What the class panel shows. */
export async function report(store: Store, room: Classroom, now: number): Promise<Report> {
  const rows = new Map<string, Row & { asks: Map<string, number> }>();
  function seen(who: string, day: string, time: string) {
    const row = rows.get(who) ?? { number: who, names: [], played: false, today: 0, total: 0, unanswered: 0, most: '', last: '', asks: new Map() };
    rows.set(who, row);
    const at = `${day}T${time.slice(0, 2)}:${time.slice(2, 4)}:${time.slice(4, 6)}Z`;
    if (at > row.last) row.last = at;
    return row;
  }
  for (const key of await store.keys('joined/')) {
    const [, day, who, time] = key.split('/');
    const row = seen(who, day, time);
    if (!time.endsWith('-web')) row.played = true;
  }
  for (const key of await store.keys('asked/')) {
    const [, day, who, entry] = key.split('/');
    const [time, ask, state] = entry.split('-');
    const row = seen(who, day, time);
    row.played = true;
    if (state === 'ok') {
      row.total++;
      if (day === dayOf(now)) row.today++;
    } else row.unanswered++;
    row.asks.set(ask, (row.asks.get(ask) ?? 0) + 1);
  }
  const web = rows.get(VISITORS);
  rows.delete(VISITORS);
  const learners = await Promise.all([...rows.values()].map(async ({ asks, ...row }): Promise<Row> => ({
    ...row, names: await namesOf(store, row.number), most: [...asks].sort((a, b) => b[1] - a[1])[0]?.[0] ?? '',
  })));
  learners.sort((a, b) => b.today - a.today || b.total - a.total || Number(b.played) - Number(a.played)
    || a.number.localeCompare(b.number, 'en', { numeric: true }));
  return {
    code: room.written, perDay: room.perDay, webPerDay: VISITORS_PER_DAY, keepDays: KEEP_DAYS, learners,
    web: { today: web?.today ?? 0, total: web?.total ?? 0 }, survey: await sheets(store),
  };
}

/** Takes away what is older than 30 days, and the names nobody plays under any more. The survey names nobody and stays. */
export async function forgetOld(store: Store, now: number) {
  const oldest = dayOf(now - KEEP_DAYS * DAY_MS);
  const dated = [...await store.keys('joined/'), ...await store.keys('asked/')];
  const old = dated.filter(k => k.split('/')[1] < oldest);
  const active = new Set(dated.filter(k => k.split('/')[1] >= oldest).map(k => k.split('/')[2]));
  await removeAll(store, [...old, ...(await store.keys('learner/')).filter(k => !active.has(k.split('/')[1]))]);
}

const KEPT = { learners: ['joined/', 'asked/', 'learner/'], survey: ['survey/'] };
export type Kept = keyof typeof KEPT;
export const isKept = (value: unknown): value is Kept => value === 'learners' || value === 'survey';

/** The learners or the survey, all of it: the teacher can take away one and keep the other. */
export async function forget(store: Store, kept: Kept) {
  for (const prefix of KEPT[kept]) await removeAll(store, await store.keys(prefix));
}

async function removeAll(store: Store, keys: string[]) {
  for (let i = 0; i < keys.length; i += 20) await Promise.all(keys.slice(i, i + 20).map(k => store.remove(k)));
}

/** Null while no password of eight characters or more is set: then the page stays closed. */
export function mayTeach(password: unknown, env: Record<string, string | undefined>) {
  const wanted = env.CLASS_TEACHER_PASSWORD ?? '';
  return wanted.length < 8 ? null : typeof password === 'string' && same(password, wanted);
}
