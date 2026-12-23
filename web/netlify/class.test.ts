import { mkdtempSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { BlobsServer } from '@netlify/blobs/server';
import { afterAll, afterEach, beforeAll, beforeEach, describe, expect, it, vi } from 'vitest';
import assistant from './functions/assistant';
import teacher from './functions/class';
import bank from '../../data/quiz/bank.json';
import { classroom, enrolled, forgetOld, KEEP_DAYS, record, report, WEB_PER_DAY, whole } from './functions/lib/classroom';
import { keepInMemory, keepOnNetlify, openStore } from './functions/lib/store';

const PASSWORD = 'open-sesame';
const ayse = { name: 'Ayşe K.', number: '123', code: 'TURNA-482' };
const mehmet = { name: 'Mehmet T.', number: '45', code: 'turna 482' };
const quiz = { ask: 'quiz', quiz: { id: bank.questions[0].id, picked: 1 }, language: 'tr' };
const web = { build: {}, findings: [], metrics: { allUpWeightG: null, totalMaxThrustG: null, thrustToWeight: null,
  hoverThrottle: null, flightTimeMin: null, payloadPowerW: null } };
const good = JSON.stringify({ answer: 'Çünkü öyle.', suggestions: [] });

let provider: ReturnType<typeof vi.fn<typeof fetch>>;
let callers = 0;
const post = (body: unknown) => new Request('https://example.org/api', { method: 'POST', body: JSON.stringify(body) });
const ask = (body: unknown) => assistant(post(body), { ip: `class-${++callers}` });
const table = async (body: unknown = { password: PASSWORD }, ip = `teacher-${++callers}`) => teacher(post(body), { ip });
const read = async () => await (await table()).json() as Awaited<ReturnType<typeof report>>;

beforeEach(() => {
  for (const [name, value] of Object.entries({ LLM_PROVIDER: 'openai', LLM_MODEL: 'm', LLM_API_KEY: 'k', LLM_PER_MINUTE: '1000',
    CLASS_CODE: 'Turna-482', CLASS_QUESTIONS_PER_DAY: '3', CLASS_TEACHER_PASSWORD: PASSWORD })) vi.stubEnv(name, value);
  provider = vi.fn<typeof fetch>().mockImplementation(async () => Response.json({ choices: [{ message: { content: good } }] }));
});

afterEach(() => {
  vi.unstubAllGlobals();
  vi.unstubAllEnvs();
  vi.useRealTimers();
  keepOnNetlify();
});

describe('who may ask', () => {
  const room = classroom({ CLASS_CODE: 'Turna-482' })!;

  it('reads the class from the environment, and is off without a code', () => {
    expect(classroom({})).toBeNull();
    expect(classroom({ CLASS_CODE: ' - ' })).toBeNull();
    expect(room.perDay).toBe(12);
    expect([whole('5', 12, 1000), whole('0', 12, 1000), whole('1001', 12, 1000), whole('many', 12, 1000)]).toEqual([5, 12, 12, 12]);
  });

  it('takes the code however it is typed, and only real names and numbers', () => {
    for (const code of ['TURNA-482', 'turna482', ' Turna 482 ']) expect(enrolled({ ...ayse, code }, room)).toEqual({ name: 'Ayşe K.', number: '123' });
    expect(enrolled({ ...ayse, code: 'SINIF' }, classroom({ CLASS_CODE: 'sınıf' })!)).not.toBeNull();
    for (const name of ['محمد ع.', 'Işıl  Ö.', "O'Neil J.", 'Li']) expect(enrolled({ ...ayse, name }, room), name).not.toBeNull();
    for (const wrong of [null, 'x', {}, { ...ayse, code: 'turna-483' }, { ...ayse, code: '' }, { ...ayse, name: 'A' }, { ...ayse, name: '<b>x</b>' },
      { ...ayse, name: 'x'.repeat(31) }, { ...ayse, number: '' }, { ...ayse, number: '12a' }, { ...ayse, number: '1/2' }, { ...ayse, number: 123 },
      { ...ayse, number: '12345678901' }]) expect(enrolled(wrong, room), JSON.stringify(wrong)).toBeNull();
  });
});

// The same behaviour in the memory of `npm run dev` and in Netlify's storage (its own local server).
describe.each(['memory', 'netlify'])('the class records in %s', where => {
  let server: BlobsServer, folder: string;

  beforeAll(async () => {
    if (where !== 'netlify') return;
    folder = mkdtempSync(join(tmpdir(), 'flyzone-class-'));
    server = new BlobsServer({ directory: folder, token: 'test' });
  });
  afterAll(async () => {
    if (where !== 'netlify') return;
    await server.stop();
    rmSync(folder, { recursive: true });
  });
  beforeEach(async () => {
    if (where === 'memory') keepInMemory(true);
    else {
      port ??= (await server.start()).port;
      const edgeURL = `http://localhost:${port}`;
      vi.stubEnv('NETLIFY_BLOBS_CONTEXT', Buffer.from(JSON.stringify({ edgeURL, uncachedEdgeURL: edgeURL, siteID: 'site', token: 'test' })).toString('base64'));
      await teacher(post({ password: PASSWORD, erase: true }), { ip: `clean-${++callers}` });
    }
    const real = globalThis.fetch;
    vi.stubGlobal('fetch', ((url, init) => String(url).includes('api.openai.com') ? provider(url, init) : real(url, init)) as typeof fetch);
  });
  let port: number | undefined;

  it('refuses a game question without the right learner, before the provider is asked', async () => {
    for (const learner of [undefined, { ...ayse, code: 'wrong' }, { ...ayse, number: 'x' }]) expect((await ask({ ...quiz, learner })).status).toBe(401);
    expect(provider).not.toHaveBeenCalled();
    expect((await read()).learners).toEqual([]);
  });

  it('gives each learner a daily share of answers and tells the teacher', async () => {
    for (let i = 0; i < 3; i++) expect((await ask({ ...quiz, learner: ayse })).status).toBe(200);
    expect((await ask({ ...quiz, learner: ayse })).status).toBe(403);
    expect((await ask({ ...quiz, learner: { ...ayse, name: 'Ali V.' } })).status, 'another name does not give a new share').toBe(403);
    expect((await ask({ ask: 'part', part: 'unitree-l2', learner: mehmet })).status).toBe(200);
    expect(provider).toHaveBeenCalledTimes(4);
    const { learners, perDay, web: site } = await read();
    expect(perDay).toBe(3);
    expect(learners.map(row => ({ ...row, last: undefined }))).toEqual([
      { number: '123', names: ['Ayşe K.'], today: 3, total: 3, unanswered: 0, most: 'quiz', last: undefined },
      { number: '45', names: ['Mehmet T.'], today: 1, total: 1, unanswered: 0, most: 'part', last: undefined },
    ]);
    expect(Math.abs(Date.now() - Date.parse(learners[0].last))).toBeLessThan(60_000);
    expect(site).toEqual({ today: 0, total: 0 });
  });

  it('does not count a question without an answer, and shows it', async () => {
    provider.mockImplementationOnce(async () => new Response(null, { status: 429 }));
    expect((await ask({ ...quiz, learner: ayse })).status).toBe(502);
    for (let i = 0; i < 3; i++) expect((await ask({ ...quiz, learner: ayse })).status).toBe(200);
    expect((await read()).learners[0]).toMatchObject({ today: 3, unanswered: 1 });
  });

  it('starts a new share every day, and forgets after 30 days', async () => {
    const store = openStore(), first = Date.parse('2026-12-01T10:00:00Z'), day = 86_400_000, room = classroom(process.env)!;
    for (const [who, at] of [[ayse, first], [ayse, first + day], [mehmet, first]] as const) await record(store, who, 'quiz', true, at);
    expect((await report(store, room, first + day)).learners[0]).toMatchObject({ number: '123', today: 1, total: 2 });
    await forgetOld(store, first + KEEP_DAYS * day);
    expect((await report(store, room, first + day)).learners).toHaveLength(2);
    await forgetOld(store, first + (KEEP_DAYS + 1) * day);
    expect((await report(store, room, first + day)).learners).toMatchObject([{ number: '123', total: 1 }]);
    expect(await store.keys('learner/')).toEqual(['learner/123']);
  });

  it('shows two names typed for one number', async () => {
    await ask({ ...quiz, learner: ayse });
    await ask({ ...quiz, learner: { ...ayse, name: 'Ali V.' } });
    expect((await read()).learners[0].names).toEqual(['Ayşe K.', 'Ali V.']);
  });

  it('counts the website apart, with a share of its own', async () => {
    const store = openStore();
    expect((await ask(web)).status).toBe(200);
    expect((await read()).web).toEqual({ today: 1, total: 1 });
    await Promise.all(Array.from({ length: WEB_PER_DAY }, () => record(store, null, 'web', true, Date.now())));
    expect((await ask(web)).status).toBe(429);
    expect((await ask({ ...quiz, learner: ayse })).status, 'the learners keep theirs').toBe(200);
  });

  it('deletes everything when the teacher asks', async () => {
    await ask({ ...quiz, learner: ayse });
    expect(await (await table({ password: PASSWORD, erase: true })).json()).toMatchObject({ learners: [] });
    expect([...await openStore().keys('asked/'), ...await openStore().keys('learner/')]).toEqual([]);
  });
});

describe('privacy and faults', () => {
  beforeEach(() => {
    keepInMemory(true);
    vi.stubGlobal('fetch', provider);
  });

  it('never shows the provider or the log who asks', async () => {
    const log = vi.spyOn(console, 'error').mockImplementation(() => {});
    await ask({ ...quiz, learner: ayse });
    const sent = JSON.stringify(provider.mock.calls);
    for (const secret of ['Ayşe', '"123"', 'TURNA', '\\"learner\\"']) expect(sent).not.toContain(secret);
    expect(log).not.toHaveBeenCalled();
    log.mockRestore();
  });

  it('answers without counting while the records are out of reach', async () => {
    const log = vi.spyOn(console, 'error').mockImplementation(() => {});
    vi.spyOn(openStore(), 'keys').mockRejectedValue(new Error('Ayşe K. 123'));
    vi.spyOn(openStore(), 'write').mockRejectedValue(new Error('Ayşe K. 123'));
    expect((await ask({ ...quiz, learner: ayse })).status).toBe(200);
    expect(JSON.stringify(log.mock.calls)).not.toMatch(/Ayşe|123/);
    expect((await table()).status).toBe(502);
    vi.restoreAllMocks();
  });

  it('asks nobody for a name and counts nothing without a class', async () => {
    vi.stubEnv('CLASS_CODE', '');
    expect((await ask(quiz)).status).toBe(200);
    expect((await ask({ ...quiz, learner: ayse })).status).toBe(200);
    expect(await openStore().keys('')).toEqual([]);
    expect((await table()).status).toBe(503);
  });

  it('opens the table for the password only, and slows guessing down', async () => {
    expect((await table({ password: 'wrong-password' })).status).toBe(401);
    expect((await table({})).status).toBe(401);
    expect((await table(null)).status).toBe(401);
    expect((await table({ password: 'wrong-password', erase: true })).status).toBe(401);
    for (let i = 0; i < 20; i++) await table({ password: 'guess' + i }, 'guesser');
    expect((await table({ password: PASSWORD }, 'guesser')).status).toBe(429);
    vi.stubEnv('CLASS_TEACHER_PASSWORD', 'short');
    expect((await table({ password: 'short' })).status, 'a short password opens nothing').toBe(503);
  });
});
