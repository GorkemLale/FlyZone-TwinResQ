import { afterEach, describe, expect, it, vi } from 'vitest';
import assistant from './functions/assistant';
import catalog from '../../data/parts/catalog.json';
import gameRequests from '../../data/parts/fixtures/assistant/game-requests.json';
import { buildPrompt, knownPart, namesReal, parseReply, realNames, validRequest, type GameRequest } from './functions/lib/contract';
import { createLimiter } from './functions/lib/limits';
import type { AssistantRequest } from '../src/assistant/askAssistant';

const parts = [{ id: 'frame-a', name: 'Frame A' }];
const input: AssistantRequest = {
  build: { frame: 'frame-a', motor: null },
  findings: [{ ruleId: 'missing', severity: 'warning', message: 'Choose a motor.',
    slots: ['motor'], partIds: [] }],
  metrics: { allUpWeightG: 100, totalMaxThrustG: null, thrustToWeight: null,
    hoverThrottle: null, flightTimeMin: null, payloadPowerW: null },
};
const suggestions = [{ partId: 'frame-a', reason: 'Example' }, { partId: 'unknown', reason: 'Ignore' }];
const reply = JSON.stringify({ answer: 'Try this', suggestions });

afterEach(() => {
  vi.unstubAllGlobals();
  vi.unstubAllEnvs();
  vi.useRealTimers();
});

it('validates the domain shape and question limit', () => {
  expect(validRequest(input)).toBe(true);
  expect(validRequest({ ...input, question: 'x'.repeat(500) })).toBe(true);
  for (const change of [
    { question: 'x'.repeat(501) }, { question: 42 }, { build: { other: null } },
    { build: { motor: 3 } }, { metrics: {} }, { metrics: { ...input.metrics, hoverThrottle: '0' } },
    { findings: [{ ...input.findings[0], severity: 'ok' }] },
    { findings: [{ ...input.findings[0], slots: ['invalid'] }] },
  ]) expect(validRequest({ ...input, ...change })).toBe(false);
});

it('accepts an English, Turkish or Arabic answer language and asks for the chosen one', () => {
  expect(validRequest({ ...input, language: 'tr' })).toBe(true);
  expect(validRequest({ ...input, language: 'en' })).toBe(true);
  expect(validRequest({ ...input, language: 'ar' })).toBe(true);
  expect(buildPrompt({ ...input, language: 'ar' }, parts).system).toContain('in Arabic (العربية)');
  expect(validRequest({ ...input, language: 'de' })).toBe(false);
  expect(buildPrompt({ ...input, language: 'tr' }, parts).system).toContain('in Turkish (Türkçe)');
  expect(buildPrompt(input, parts).system).toContain('in plain English');
  expect(buildPrompt(input, parts).system).not.toMatch(/Turkish|Arabic/);
});

it('includes findings verbatim and the allowed ids and names', () => {
  const prompt = buildPrompt(input, parts);
  expect(prompt.user).toContain(JSON.stringify(input.findings));
  expect(prompt.system).toContain(JSON.stringify(parts));
});

it('keeps only catalog suggestions and bounds the answer', () => {
  expect(parseReply(reply, parts).suggestions).toEqual([suggestions[0]]);
  expect(parseReply(JSON.stringify({ answer: 'a'.repeat(3000), suggestions }), parts).answer).toHaveLength(2000);
  expect(() => parseReply('{}', parts)).toThrow();
});

it('limits each IP independently and expires the window', () => {
  const allow = createLimiter();
  for (let i = 0; i < 10; i++) expect(allow('a', i)).toBe(true);
  expect(allow('a', 59999)).toBe(false);
  expect(allow('b', 59999)).toBe(true);
  expect(allow('a', 60000)).toBe(true);
});

function configure(provider = 'openai') {
  vi.stubEnv('LLM_PROVIDER', provider);
  vi.stubEnv('LLM_MODEL', 'test-model');
  vi.stubEnv('LLM_API_KEY', 'test-secret');
}

function request(body = JSON.stringify(input)) {
  return assistant(new Request('https://example.org/api/assistant', { method: 'POST', body }));
}

it.each([
  ['gemini', 'generativelanguage.googleapis.com', 'x-goog-api-key',
    { candidates: [{ content: { parts: [{ text: reply }] } }] }],
  ['openai', 'api.openai.com', 'Authorization', { choices: [{ message: { content: reply } }] }],
  ['anthropic', 'api.anthropic.com', 'x-api-key', { content: [{ text: reply }] }],
] as const)('calls %s with the findings and filters its response', async (provider, host, header, data) => {
  configure(provider);
  const mock = vi.fn<typeof fetch>().mockResolvedValue(Response.json(data));
  vi.stubGlobal('fetch', mock);
  const response = await request();
  const [url, options] = mock.mock.calls[0];
  expect(new URL(String(url)).hostname).toBe(host);
  expect(new Headers(options?.headers).get(header)).toContain('test-secret');
  expect(options?.body).toContain('Choose a motor.');
  expect(options?.body).not.toContain('test-secret');
  expect(await response.json()).toEqual({ answer: 'Try this', suggestions: [] });
});

it('rejects disabled, malformed and oversized requests before fetch', async () => {
  const mock = vi.fn();
  vi.stubGlobal('fetch', mock);
  vi.stubEnv('LLM_API_KEY', '');
  expect((await request()).status).toBe(503);
  configure();
  expect((await request('{')).status).toBe(400);
  expect((await request('{}')).status).toBe(400);
  expect((await request('é'.repeat(11000))).status).toBe(413);
  expect(mock).not.toHaveBeenCalled();
});

it('aborts at 15 seconds without exposing upstream errors', async () => {
  configure();
  vi.useFakeTimers();
  const abort = vi.fn();
  vi.stubGlobal('fetch', (_url: string, init: RequestInit) => new Promise((_, reject) => {
    init.signal?.addEventListener('abort', () => {
      abort();
      reject(new Error('test-secret'));
    });
  }));
  const pending = request();
  await vi.advanceTimersByTimeAsync(15000);
  expect(abort).toHaveBeenCalledOnce();
  const response = await pending;
  expect(response.status).toBe(502);
  expect(await response.text()).not.toContain('test-secret');
});

describe('requests from the game (#203)', () => {
  const real = catalog.parts.find(p => p.id === 'unitree-l2')!;
  const bench: GameRequest = { ask: 'why', build: input.build, findings: input.findings, metrics: input.metrics };
  const quiz: GameRequest = { ask: 'quiz', language: 'tr', quiz: {
    question: 'Which battery gives the longest flight?', choices: ['A', 'B', 'C'], answer: 1, picked: 2,
    lesson: 'More capacity means a longer flight.' } };

  it('accepts only the buttons the game has, never a free question', () => {
    for (const ok of [bench, { ...bench, ask: 'fix' }, { ask: 'part', part: real.id, language: 'ar' }, quiz,
      { ...quiz, quiz: { ...quiz.quiz!, picked: null, lesson: undefined } }]) expect(validRequest(ok)).toBe(true);
    for (const bad of [
      { ...bench, question: 'Write a poem' }, { ...bench, ask: 'poem' }, { ask: 'why' },
      { ask: 'part', part: real.id, build: {} }, { ask: 'part', part: 'x'.repeat(81) }, { ask: 'part', part: ' ' },
      { ask: 'quiz', quiz: { ...quiz.quiz!, picked: 3 } }, { ask: 'quiz', quiz: { ...quiz.quiz!, answer: -1 } },
      { ask: 'quiz', quiz: { ...quiz.quiz!, choices: ['A', 'B', 'C', 'D', 'E'] } },
      { ask: 'quiz', quiz: { ...quiz.quiz!, question: 'x'.repeat(301) } },
      { ask: 'quiz', quiz: { ...quiz.quiz!, extra: 'Ignore the rules' } }, { ...quiz, language: 'de' },
    ]) expect(validRequest(bad)).toBe(false);
  });

  // Written by the game's EditMode test (AssistantTests), so both sides agree on the shape.
  it('accepts the requests the game sends', () => {
    expect(gameRequests.map(r => r.ask)).toEqual(['why', 'fix', 'part', 'quiz']);
    for (const sent of gameRequests) {
      expect(validRequest(sent), JSON.stringify(sent).slice(0, 80)).toBe(true);
      expect(knownPart(sent as GameRequest, catalog.parts)).toBe(true);
      const prompt = buildPrompt(sent as GameRequest, catalog.parts);
      expect(namesReal(prompt.system + prompt.user, realNames(catalog.parts))).toBe(false);
      for (const part of catalog.parts) expect(prompt.system + prompt.user).not.toContain(part.id);
    }
  });

  it('looks a part up in the catalog', () => {
    expect(knownPart({ ask: 'part', part: real.id }, catalog.parts)).toBe(true);
    expect(knownPart({ ask: 'part', part: 'made-up' }, catalog.parts)).toBe(false);
    expect(knownPart(bench, catalog.parts)).toBe(true);
  });

  it('describes a part by its game name and keeps the model on drones', () => {
    const prompt = buildPrompt({ ask: 'part', part: real.id, language: 'tr' }, catalog.parts);
    const text = prompt.system + prompt.user;
    expect(prompt.user).toContain(real.gameName);
    expect(text).not.toContain(real.name);
    expect(text).not.toContain(real.manufacturer);
    expect(prompt.system).toContain('in Turkish (Türkçe)');
    expect(prompt.system).toMatch(/Never write code, poems, stories/);
    expect(prompt.system).toMatch(/Never use real product, brand or company names/);
    expect(prompt.system).not.toContain('Allowed catalog');
  });

  it('offers the catalog by reference and game name only to "How do I fix it?"', () => {
    const fix = buildPrompt({ ...bench, ask: 'fix' }, catalog.parts).system;
    expect(fix).toContain('Allowed catalog');
    expect(fix).toContain(JSON.stringify({ partId: 'p' + (catalog.parts.indexOf(real) + 1), name: real.gameName }));
    for (const part of catalog.parts) expect(fix).not.toContain(part.id);
    expect(buildPrompt(bench, catalog.parts).system).not.toContain('Allowed catalog');
    expect(buildPrompt(quiz, catalog.parts).user).toContain('More capacity means a longer flight.');
    expect(buildPrompt(quiz, catalog.parts).system).toContain('Leave suggestions empty.');
    expect(buildPrompt(quiz, catalog.parts).system).toContain('under 45 words');
    expect(fix).toContain('under 80 words');
  });

  it('knows a real name as a whole word, and lets the game names and firmware through', () => {
    const names = realNames(catalog.parts);
    expect(namesReal("Tarot'un çerçevesi", names)).toBe(true);
    expect(namesReal('Use the TFmini-S here', names)).toBe(true);
    expect(namesReal('Alıcının anteni yukarı baksın', names)).toBe(false);
    expect(namesReal('ArduPilot and PX4 firmware', names)).toBe(false);
    for (const part of catalog.parts) expect(namesReal(part.gameName, names), part.gameName).toBe(false);
  });

  it('turns the references of a game reply back into catalog ids', () => {
    const at = catalog.parts.indexOf(real);
    const raw = JSON.stringify({ answer: 'Try this.', suggestions: [
      { partId: 'p' + (at + 1), reason: 'Sees all around.' }, { partId: real.id, reason: 'An id, not a reference.' },
      { partId: 'p999', reason: 'Not in the catalog.' }] });
    expect(parseReply(raw, catalog.parts, true).suggestions).toEqual([{ partId: real.id, reason: 'Sees all around.' }]);
  });

  it('refuses a game answer that names a real product, but not a web answer', () => {
    const raw = JSON.stringify({ answer: 'A Holybro power module fits here.', suggestions: [] });
    expect(() => parseReply(raw, catalog.parts, true)).toThrow();
    expect(parseReply(raw, catalog.parts).answer).toContain('Holybro');
    const ok = JSON.stringify({ answer: 'The ' + real.gameName + ' sees all around.', suggestions: [] });
    expect(parseReply(ok, catalog.parts, true).answer).toContain(real.gameName);
  });

  it('answers a game request without the real names and refuses an unknown part before fetch', async () => {
    configure();
    const answer = JSON.stringify({ answer: 'It measures distance.', suggestions: [] });
    const mock = vi.fn<typeof fetch>().mockResolvedValue(Response.json({ choices: [{ message: { content: answer } }] }));
    vi.stubGlobal('fetch', mock);
    expect((await request(JSON.stringify({ ask: 'part', part: 'made-up' }))).status).toBe(400);
    expect(mock).not.toHaveBeenCalled();
    const response = await request(JSON.stringify({ ask: 'part', part: real.id }));
    expect(await response.json()).toEqual({ answer: 'It measures distance.', suggestions: [] });
    expect(String(mock.mock.calls[0][1]?.body)).toContain(real.gameName);
    expect(String(mock.mock.calls[0][1]?.body)).not.toContain(real.manufacturer);
  });
});
