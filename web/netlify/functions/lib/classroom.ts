import { createHash, randomUUID, timingSafeEqual } from 'node:crypto';
import type { Ask } from './contract';
import type { Store } from './store';

/**
 * Who asks the helper how much (#213). A learner is a school number with the name typed beside it: no account, no
 * password. Nothing here reaches the AI provider.
 */
export interface Learner {
  name: string;
  number: string;
}

export interface Classroom {
  code: string;
  /** Answers a day for one learner. */
  perDay: number;
}

/** Everybody on the website together: the web builder has no names, and must not use up the learners' share. */
export const WEB = 'web', WEB_PER_DAY = 100;
export const KEEP_DAYS = 30;
const DAY_MS = 86_400_000;

/** A whole number from 1 to max; anything else is a slip and gives the fallback. */
export function whole(value: string | undefined, fallback: number, max: number) {
  const wanted = /^\d{1,6}$/.test(value?.trim() ?? '') ? Number(value) : 0;
  return wanted >= 1 && wanted <= max ? wanted : fallback;
}

// However a learner types the code: "turna 482", "TURNA-482", with a Turkish ı or İ.
function plainCode(value: string) {
  return value.normalize('NFKD').replace(/\p{M}/gu, '').replace(/ı/g, 'i').toLowerCase().replace(/[^\p{L}\p{N}]/gu, '');
}

function same(a: string, b: string) {
  const digest = (text: string) => createHash('sha256').update(text).digest();
  return timingSafeEqual(digest(a), digest(b));
}

/** The class set up in the environment; null when learners may ask without a name. */
export function classroom(env: Record<string, string | undefined>): Classroom | null {
  const code = plainCode(env.CLASS_CODE ?? '');
  return code ? { code, perDay: whole(env.CLASS_QUESTIONS_PER_DAY, 12, 1000) } : null;
}

/** The learner of a request, if the name and number are usable and the code is the class's. */
export function enrolled(value: unknown, room: Classroom): Learner | null {
  if (!value || typeof value !== 'object') return null;
  const { name, number, code } = value as Record<string, unknown>;
  if (typeof name !== 'string' || typeof number !== 'string' || typeof code !== 'string' || code.length > 60) return null;
  const clean = name.normalize('NFC').trim().replace(/\s+/g, ' ');
  if (clean.length < 2 || clean.length > 30 || !/^\p{L}[\p{L}\p{M} .'’-]*$/u.test(clean) || !/^\d{1,10}$/.test(number)) return null;
  return same(plainCode(code), room.code) ? { name: clean, number } : null;
}

// Cloudflare's free allowance starts again at 00:00 UTC, so a learner's share does too.
const dayOf = (now: number) => new Date(now).toISOString().slice(0, 10);

/** How many answers this learner (or the website) had today. */
export async function answeredToday(store: Store, who: string, now: number) {
  return (await store.keys(`asked/${dayOf(now)}/${who}/`)).filter(k => k.includes('-ok-')).length;
}

/**
 * One small record for each question. What the teacher's table needs is in the key, so counting reads no values and two
 * questions at the same moment cannot overwrite each other.
 */
export async function record(store: Store, learner: Learner | null, ask: Ask | 'web', answered: boolean, now: number) {
  const time = new Date(now).toISOString().slice(11, 19).replaceAll(':', '');
  await store.write(`asked/${dayOf(now)}/${learner?.number ?? WEB}/${time}-${ask}-${answered ? 'ok' : 'no'}-${randomUUID().slice(0, 8)}`, 1);
  if (!learner) return;
  // Two names for one number are both kept: the teacher sees when somebody types the number of another learner.
  const names = await namesOf(store, learner.number);
  if (!names.includes(learner.name) && names.length < 5) await store.write(`learner/${learner.number}`, [...names, learner.name]);
}

async function namesOf(store: Store, number: string) {
  const names = await store.read(`learner/${number}`);
  return Array.isArray(names) ? names.filter((n): n is string => typeof n === 'string') : [];
}

export interface Row {
  number: string;
  names: string[];
  today: number;
  total: number;
  /** Questions that got no answer; they do not count as part of the daily share. */
  unanswered: number;
  most: string;
  /** When the last question came, as an ISO time. */
  last: string;
}

export interface Report {
  perDay: number;
  webPerDay: number;
  keepDays: number;
  learners: Row[];
  web: { today: number; total: number };
}

/** The teacher's table. */
export async function report(store: Store, room: Classroom, now: number): Promise<Report> {
  const rows = new Map<string, Row & { asks: Map<string, number> }>();
  for (const key of await store.keys('asked/')) {
    const [, day, who, entry] = key.split('/');
    const [time, ask, state] = entry.split('-');
    const row = rows.get(who) ?? { number: who, names: [], today: 0, total: 0, unanswered: 0, most: '', last: '', asks: new Map() };
    rows.set(who, row);
    if (state === 'ok') {
      row.total++;
      if (day === dayOf(now)) row.today++;
    } else row.unanswered++;
    row.asks.set(ask, (row.asks.get(ask) ?? 0) + 1);
    const at = `${day}T${time.slice(0, 2)}:${time.slice(2, 4)}:${time.slice(4, 6)}Z`;
    if (at > row.last) row.last = at;
  }
  const web = rows.get(WEB);
  rows.delete(WEB);
  const learners = await Promise.all([...rows.values()].map(async ({ asks, ...row }): Promise<Row> => ({
    ...row, names: await namesOf(store, row.number), most: [...asks].sort((a, b) => b[1] - a[1])[0][0],
  })));
  learners.sort((a, b) => b.today - a.today || b.total - a.total || a.number.localeCompare(b.number, 'en', { numeric: true }));
  return { perDay: room.perDay, webPerDay: WEB_PER_DAY, keepDays: KEEP_DAYS, learners, web: { today: web?.today ?? 0, total: web?.total ?? 0 } };
}

/** Takes away what is older than 30 days, and the names nobody asks under any more. */
export async function forgetOld(store: Store, now: number) {
  const oldest = dayOf(now - KEEP_DAYS * DAY_MS);
  const asked = await store.keys('asked/');
  const old = asked.filter(k => k.split('/')[1] < oldest);
  const active = new Set(asked.filter(k => k.split('/')[1] >= oldest).map(k => k.split('/')[2]));
  await removeAll(store, [...old, ...(await store.keys('learner/')).filter(k => !active.has(k.split('/')[1]))]);
}

export async function forgetEverything(store: Store) {
  await removeAll(store, [...await store.keys('asked/'), ...await store.keys('learner/')]);
}

async function removeAll(store: Store, keys: string[]) {
  for (let i = 0; i < keys.length; i += 20) await Promise.all(keys.slice(i, i + 20).map(k => store.remove(k)));
}

/** Null while no password of eight characters or more is set: then the page stays closed. */
export function mayTeach(password: unknown, env: Record<string, string | undefined>) {
  const wanted = env.CLASS_TEACHER_PASSWORD ?? '';
  return wanted.length < 8 ? null : typeof password === 'string' && same(password, wanted);
}
