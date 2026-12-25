import { mkdtempSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { BlobsServer } from '@netlify/blobs/server';
import { afterAll, afterEach, beforeAll, beforeEach, describe, expect, it, vi } from 'vitest';
import assistant from './functions/assistant';
import teacher from './functions/class';
import joinClass from './functions/join';
import survey from './functions/survey';
import bank from '../../data/quiz/bank.json';
import questions from '../../data/survey/questions.json';
import { classroom, enrolled, forgetOld, KEEP_DAYS, record, report, signIn, VISITORS_PER_DAY, whole } from './functions/lib/classroom';
import { SCHOOL_PER_MINUTE } from './functions/lib/limits';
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
const enter = (learner: unknown, ip = `class-${++callers}`, from?: unknown) => joinClass(post({ learner, from }), { ip });
const answers = { fun: '5', learned: '4', build: '2', fly: '3', again: '5', best: 'search', change: 'missions' };
const sheetId = () => (++callers).toString(16).padStart(32, '0');
const fillIn = (body: Record<string, unknown> = {}, ip = `class-${++callers}`) => survey(post({ code: 'turna 482', id: sheetId(), answers, ...body }), { ip });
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
    for (const [number, code] of [[' ١٢٣ ', 'TURNA-٤٨٢'], ['۱۲۳', 'turna ۴۸۲']])
      expect(enrolled({ ...ayse, number, code }, room), 'typed on an Arabic or a Persian keyboard').toEqual({ name: 'Ayşe K.', number: '123' });
    expect(enrolled({ ...ayse, code: '482' }, classroom({ CLASS_CODE: '٤٨٢' })!), 'or by the teacher').not.toBeNull();
    expect(enrolled({ ...ayse, code: 'TURNA-٤٨٣' }, room)).toBeNull();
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
      for (const erase of ['learners', 'survey']) await teacher(post({ password: PASSWORD, erase }), { ip: `clean-${++callers}` });
    }
    const real = globalThis.fetch;
    vi.stubGlobal('fetch', ((url, init) => String(url).includes('api.openai.com') ? provider(url, init) : real(url, init)) as typeof fetch);
  });
  let port: number | undefined;

  it('refuses a sign-in that is not right, before the provider is asked', async () => {
    for (const learner of [{ ...ayse, code: 'wrong' }, { ...ayse, number: 'x' }]) expect((await ask({ ...quiz, learner })).status).toBe(401);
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
      { number: '123', names: ['Ayşe K.'], played: true, today: 3, total: 3, unanswered: 0, most: 'quiz', last: undefined },
      { number: '45', names: ['Mehmet T.'], played: true, today: 1, total: 1, unanswered: 0, most: 'part', last: undefined },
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

  it('shows two names typed for one number, but not two spellings of one', async () => {
    await ask({ ...quiz, learner: ayse });
    for (const name of ['Ali V.', 'ayşe k', 'AYSE K.']) await ask({ ...quiz, learner: { ...ayse, name } });
    expect((await read()).learners[0].names).toEqual(['Ayşe K.', 'Ali V.']);
  });

  it('lets visitors of the website and the game try the helper, with one share for all of them', async () => {
    const store = openStore();
    expect((await ask(web)).status).toBe(200);
    expect((await ask(quiz)).status, 'a player without a class').toBe(200);
    expect(await read()).toMatchObject({ web: { today: 2, total: 2 }, learners: [] });
    await Promise.all(Array.from({ length: VISITORS_PER_DAY }, () => record(store, null, 'web', true, Date.now())));
    expect((await ask(web)).status).toBe(429);
    expect((await ask(quiz)).status, 'now the game asks who plays').toBe(401);
    expect((await ask({ ...quiz, learner: ayse })).status, 'the learners keep theirs').toBe(200);
  });

  it('has a learner on the panel from the sign-in on, before any question', async () => {
    expect((await enter(ayse)).status).toBe(200);
    expect((await enter(ayse)).status).toBe(200);
    expect((await enter(mehmet)).status).toBe(200);
    await ask({ ...quiz, learner: mehmet });
    const { learners, code } = await read();
    expect(code, 'as the teacher wrote it, to read out').toBe('Turna-482');
    expect(learners).toMatchObject([
      { number: '45', names: ['Mehmet T.'], today: 1, most: 'quiz' }, { number: '123', names: ['Ayşe K.'], today: 0, total: 0, unanswered: 0, most: '' }]);
    expect(Math.abs(Date.now() - Date.parse(learners[1].last))).toBeLessThan(60_000);
  });

  it('tells who has only registered on the website from who has played', async () => {
    for (const learner of [ayse, mehmet]) expect((await enter(learner, undefined, 'web')).status).toBe(200);
    const played = async () => Object.fromEntries((await read()).learners.map(row => [row.number, row.played]));
    expect(await played()).toEqual({ 45: false, 123: false });
    expect(Math.abs(Date.now() - Date.parse((await read()).learners[0].last))).toBeLessThan(60_000);
    expect((await enter({ ...ayse, name: 'ayse k' })).status, 'the game does not say where it asks from').toBe(200);
    expect(await played()).toEqual({ 45: false, 123: true });
    expect((await read()).learners.map(row => row.number), 'who has not played comes last').toEqual(['123', '45']);
    await ask({ ...quiz, learner: mehmet });
    expect(await played()).toEqual({ 45: true, 123: true });
    expect((await read()).learners.map(row => row.names)).toEqual([['Mehmet T.'], ['Ayşe K.']]);
  });

  it('has no row without a name when a sign-in fails half way', async () => {
    const store = openStore(), now = Date.now();
    let left = 1;
    const failing = { ...store, write: async (key: string, value: unknown) => {
      if (left-- === 0) throw new Error('gone');
      await store.write(key, value);
    } };
    await expect(signIn(failing, ayse, now, 'game')).rejects.toThrow('gone');
    expect((await read()).learners).toEqual([]);
    await signIn(store, ayse, now, 'game');
    expect((await read()).learners).toMatchObject([{ number: '123', names: ['Ayşe K.'] }]);
  });

  it('forgets a sign-in after 30 days, but not the survey, which names nobody', async () => {
    const store = openStore(), first = Date.parse('2026-12-01T10:00:00Z'), day = 86_400_000;
    await signIn(store, ayse, first, 'game');
    await signIn(store, mehmet, first, 'web');
    await fillIn();
    await forgetOld(store, first + KEEP_DAYS * day);
    expect((await read()).learners).toHaveLength(2);
    await forgetOld(store, first + (KEEP_DAYS + 1) * day);
    expect(await read()).toMatchObject({ learners: [], survey: [{ answers }] });
    expect(await store.keys('learner/')).toEqual([]);
  });

  it('keeps the answers of a survey sheet and its day, nothing else', async () => {
    const id = sheetId();
    expect((await fillIn({ id, learner: ayse, name: 'Ayşe K.', number: '123' })).status).toBe(200);
    expect((await read()).survey).toEqual([{ day: new Date().toISOString().slice(0, 10), answers }]);
    const [key, ...others] = await openStore().keys('');
    expect(others).toEqual([]);
    expect(key).toBe(`survey/${id}/${new Date().toISOString().slice(0, 10)}/fun-5_learned-4_build-2_fly-3_again-5_best-search_change-missions`);
    expect(await openStore().read(key)).toBe(1);
  });

  it('counts a sheet once when the game sends it again', async () => {
    const id = sheetId();
    for (let i = 0; i < 3; i++) expect((await fillIn({ id })).status).toBe(200);
    expect((await fillIn({ answers: { fun: '1' } })).status).toBe(200);
    expect((await read()).survey.map(sheet => sheet.answers.fun).sort()).toEqual(['1', '5']);
  });

  it('deletes the learners or the survey, whichever the teacher asks for', async () => {
    const wipe = async (erase: unknown) => await (await table({ password: PASSWORD, erase })).json() as Awaited<ReturnType<typeof read>>;
    await ask({ ...quiz, learner: ayse });
    await enter(mehmet);
    await fillIn();
    expect(await wipe(true), 'neither one nor the other').toMatchObject({ learners: [{}, {}], survey: [{}] });
    expect(await wipe('learners')).toMatchObject({ learners: [], survey: [{ answers }] });
    expect((await openStore().keys('')).every(key => key.startsWith('survey/'))).toBe(true);
    expect(await wipe('survey')).toMatchObject({ learners: [], survey: [] });
    expect(await openStore().keys('')).toEqual([]);
  });
});

describe('the name card and the survey of the game', () => {
  beforeEach(() => keepInMemory(true));

  it('tells a wrong class code from a school without a class', async () => {
    for (const wrong of [undefined, { ...ayse, code: 'TURNA-483' }, { ...ayse, number: '1/2' }]) expect((await enter(wrong)).status).toBe(401);
    for (const code of [undefined, '', 'TURNA-483', 482, 'x'.repeat(61)]) expect((await fillIn({ code })).status).toBe(401);
    vi.stubEnv('CLASS_CODE', '');
    expect((await enter(ayse)).status).toBe(404);
    expect((await fillIn()).status).toBe(404);
    expect(await openStore().keys('')).toEqual([]);
  });

  it('takes the class code in Arabic digits, for the sign-in, the survey and the helper', async () => {
    const code = 'TURNA-٤٨٢';
    expect((await enter({ ...ayse, code })).status).toBe(200);
    expect((await fillIn({ code })).status).toBe(200);
    vi.stubGlobal('fetch', provider);
    expect((await ask({ ...quiz, learner: { ...ayse, code } })).status).toBe(200);
  });

  it('takes only answers that can be picked', async () => {
    const kept = async () => (await read()).survey.at(-1)!.answers;
    expect((await fillIn({ answers: { ...answers, fun: '6', best: '<b>', age: '12', note: 'Ayşe K.' } })).status).toBe(200);
    expect(await kept()).toEqual({ learned: '4', build: '2', fly: '3', again: '5', change: 'missions' });
    for (const bad of [undefined, null, [], 'fun', {}, { fun: 5 }, { fun: '0' }, { best: '1' }]) expect((await fillIn({ answers: bad })).status, JSON.stringify(bad)).toBe(400);
    for (const id of [undefined, 7, 'short', '../'.repeat(11).slice(0, 32), sheetId() + '0']) expect((await fillIn({ id })).status, String(id)).toBe(400);
    expect((await read()).survey).toHaveLength(1);
  });

  it('asks everything in the three languages, with ids that fit into a key', () => {
    const texts = [questions.scale, ...questions.questions.flatMap(q => [q.text, ...('choices' in q ? q.choices!.map(c => c.text) : [])])];
    for (const text of texts) expect(Object.keys(text)).toEqual(['en', 'tr', 'ar']);
    expect([questions.scale.en, questions.scale.tr, questions.scale.ar].map(scale => scale.length)).toEqual([5, 5, 5]);
    for (const q of questions.questions) for (const { id } of [q, ...('choices' in q ? q.choices! : [])]) expect(id).toMatch(/^[a-z]+$/);
  });

  it('lets a whole school in from one address, and slows down a flood', async () => {
    const all = await Promise.all(Array.from({ length: SCHOOL_PER_MINUTE + 1 }, () => enter(ayse, 'one-school')));
    expect(all.filter(answer => answer.status === 200)).toHaveLength(SCHOOL_PER_MINUTE);
    expect(all.at(-1)!.status).toBe(429);
    expect((await fillIn({}, 'one-school')).status, 'the survey has a limit of its own').toBe(200);
  });

  it('says so when it could not write, so that the game sends it again', async () => {
    vi.spyOn(openStore(), 'write').mockRejectedValue(new Error('full'));
    expect((await enter(ayse)).status).toBe(502);
    expect((await fillIn()).status).toBe(502);
    vi.restoreAllMocks();
  });

  it('takes JSON by POST only', async () => {
    for (const run of [joinClass, survey]) {
      expect((await run(new Request('https://example.org/api'), { ip: 'get' })).status).toBe(405);
      expect((await run(new Request('https://example.org/api', { method: 'POST', body: '{' }), { ip: 'json' })).status).toBe(400);
    }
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
    expect((await table({ password: 'wrong-password', erase: 'learners' })).status).toBe(401);
    for (let i = 0; i < 20; i++) await table({ password: 'guess' + i }, 'guesser');
    expect((await table({ password: PASSWORD }, 'guesser')).status).toBe(429);
    vi.stubEnv('CLASS_TEACHER_PASSWORD', 'short');
    expect((await table({ password: 'short' })).status, 'a short password opens nothing').toBe(503);
  });
});
