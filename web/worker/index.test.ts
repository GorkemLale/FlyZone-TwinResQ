import { readFileSync } from 'node:fs';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import bank from '../../data/quiz/bank.json';
import { settings, type WorkersAi } from '../netlify/functions/lib/provider';
import worker, { ClassRecords } from './index';

const quiz = { ask: 'quiz', quiz: { id: bank.questions[0].id, picked: 1 }, language: 'tr' };
const learner = { name: 'Ayşe K.', number: '123', code: 'TURNA-482' };
const PASSWORD = 'open-sesame';
const reply = { answer: 'Çünkü öyle.', suggestions: [] };
// The settings that every deployment gets, from the file Cloudflare reads.
const config = JSON.parse(readFileSync('../wrangler.jsonc', 'utf8').replace(/^\s*\/\/.*$/gm, '')) as
  { vars: Record<string, string>; previews: Record<string, unknown> } & Record<string, unknown>;

let run: ReturnType<typeof vi.fn<WorkersAi['run']>>, env: Parameters<typeof worker.fetch>[1], callers = 0;
const post = (path: string, body: unknown, ip = `learner-${++callers}`) =>
  worker.fetch(new Request('https://flyzone.example.workers.dev' + path, { method: 'POST', body: JSON.stringify(body), headers: { 'cf-connecting-ip': ip } }), env);
const table = async () => (await (await post('/api/class', { password: PASSWORD })).json() as { learners: unknown[] }).learners;

beforeEach(() => {
  for (const [name, value] of Object.entries(config.vars)) vi.stubEnv(name, value);
  for (const name of ['LLM_API_KEY', 'LLM_ACCOUNT_ID', 'CLASS_CODE', 'CLASS_TEACHER_PASSWORD']) vi.stubEnv(name, '');
  run = vi.fn<WorkersAi['run']>(async () => ({ choices: [{ message: { content: JSON.stringify(reply) } }] }));
  const records = new ClassRecords(null, null);
  env = { AI: { run }, RECORDS: { getByName: () => records } };
  vi.stubGlobal('fetch', vi.fn(() => { throw new Error('The Worker must not call out'); }));
});

afterEach(() => {
  vi.unstubAllGlobals();
  vi.unstubAllEnvs();
  vi.useRealTimers();
});

describe('the helper on Cloudflare', () => {
  it('is on with the settings of the repository alone, and asks the model of its own account', async () => {
    const answer = await post('/api/assistant', quiz);
    expect(answer.status).toBe(200);
    expect(await answer.json()).toEqual(reply);
    expect(fetch, 'no address and no key').not.toHaveBeenCalled();
    const [model, input, options] = run.mock.calls[0];
    expect(model).toBe(config.vars.LLM_MODEL);
    expect(input).toMatchObject({ chat_template_kwargs: { enable_thinking: false }, response_format: { type: 'json_schema' } });
    expect((input.messages as { role: string }[]).map(m => m.role)).toEqual(['system', 'user']);
    expect(options.signal).toBeInstanceOf(AbortSignal);
  });

  it('leaves no log of who asked, as PRIVACY.md promises', () => {
    expect(config.observability).toEqual({ enabled: false });
  });

  it('is tried in a pull request with the settings of the real one', () => {
    for (const [name, value] of Object.entries(config.previews)) expect(value, name).toEqual(config[name]);
    expect(Object.keys(config.previews).sort()).toEqual(['ai', 'durable_objects', 'observability', 'vars']);
  });

  it('says that it cannot answer when the free daily allowance is used up', async () => {
    run.mockRejectedValue(new Error('The free allowance of today is used up'));
    expect((await post('/api/assistant', quiz)).status).toBe(502);
  });

  it('lets a class ask from one address, and slows down whoever asks more', async () => {
    const perMinute = settings(config.vars, env.AI)!.perMinute;
    expect(perMinute).toBe(100);
    const all = await Promise.all(Array.from({ length: perMinute + 1 }, () => post('/api/assistant', quiz, 'school')));
    expect(all.filter(r => r.status === 200)).toHaveLength(perMinute);
    expect(all.at(-1)!.status).toBe(429);
    expect((await post('/api/assistant', quiz, 'another school')).status).toBe(200);
  });

  it('knows no other address', async () => {
    expect((await post('/api/other', {})).status).toBe(404);
  });
});

describe('the class records on Cloudflare', () => {
  beforeEach(() => {
    vi.stubEnv('CLASS_CODE', 'TURNA-482');
    vi.stubEnv('CLASS_TEACHER_PASSWORD', PASSWORD);
  });

  it('counts for the teacher, keeps names from the model, and forgets after 30 days', async () => {
    vi.useFakeTimers({ now: Date.parse('2026-12-01T10:00:00Z'), toFake: ['Date'] });
    expect((await post('/api/assistant', { ...quiz, learner: { ...learner, code: 'TURNA-483' } })).status).toBe(401);
    expect((await post('/api/assistant', quiz)).status, 'a visitor').toBe(200);
    expect(await table(), 'is on nobody\'s list').toEqual([]);
    expect((await post('/api/assistant', { ...quiz, learner })).status).toBe(200);
    expect(JSON.stringify(run.mock.calls)).not.toMatch(/Ayşe|TURNA/);
    expect(await table()).toMatchObject([{ number: '123', names: ['Ayşe K.'], today: 1, total: 1 }]);

    vi.setSystemTime(Date.parse('2026-12-31T00:00:00Z'));
    await worker.scheduled(null, env);
    expect(await table()).toHaveLength(1);
    vi.setSystemTime(Date.parse('2027-01-01T00:00:00Z'));
    await worker.scheduled(null, env);
    expect(await table()).toEqual([]);
  });

  it('takes sign-ins and survey sheets, and deletes them when the teacher asks', async () => {
    expect((await post('/api/join', { learner })).status).toBe(200);
    expect((await post('/api/survey', { code: learner.code, id: 'a'.repeat(32), answers: { fun: '5' } })).status).toBe(200);
    const wipe = async (erase: string) => await (await post('/api/class', { password: PASSWORD, erase })).json();
    expect(await wipe('nothing')).toMatchObject({ learners: [{ number: '123', today: 0 }], survey: [{ answers: { fun: '5' } }] });
    expect(await wipe('learners')).toMatchObject({ learners: [], survey: [{}] });
    expect(await wipe('survey')).toMatchObject({ learners: [], survey: [] });
  });
});
