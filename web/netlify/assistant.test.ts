import { afterEach, expect, it, vi } from 'vitest';
import assistant from './functions/assistant';
import { buildPrompt, parseReply, validRequest } from './functions/lib/contract';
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
