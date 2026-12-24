import { existsSync, readdirSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import { afterEach, expect, it, vi } from 'vitest';
import { askAssistant } from '../src/assistant/askAssistant';

afterEach(() => { vi.unstubAllGlobals(); });

it.each([[503, 'unavailable'], [429, 'rate-limited'], [0, 'network']] as const)(
  'maps client failure %i to %s', async (status, code) => {
    vi.stubGlobal('fetch', status ? vi.fn().mockResolvedValue(new Response(null, { status }))
      : vi.fn().mockRejectedValue(new Error()));
    await expect(askAssistant({ build: {}, findings: [], metrics: {
      allUpWeightG: null, totalMaxThrustG: null, thrustToWeight: null,
      hoverThrottle: null, flightTimeMin: null, payloadPowerW: null,
    } })).rejects.toMatchObject({ code });
  });

it('sends the answer language and the findings without their translation templates', async () => {
  const fetch = vi.fn().mockResolvedValue(Response.json({ answer: 'Tamam', suggestions: [] }));
  vi.stubGlobal('fetch', fetch);
  const finding = { ruleId: 'missing-slot', severity: 'error' as const, message: 'Choose a part for the frame slot.',
    template: 'Choose a part for the frame slot.', args: [], slots: ['frame' as const], partIds: [] };
  await askAssistant({ build: {}, findings: [finding], language: 'tr', metrics: {
    allUpWeightG: null, totalMaxThrustG: null, thrustToWeight: null,
    hoverThrottle: null, flightTimeMin: null, payloadPowerW: null,
  } });
  const body = JSON.parse(fetch.mock.calls[0][1].body);
  expect(body.language).toBe('tr');
  expect(body.findings).toEqual([{ ruleId: 'missing-slot', severity: 'error',
    message: 'Choose a part for the frame slot.', slots: ['frame'], partIds: [] }]);
});

for (const root of ['src', 'dist']) {
  it.skipIf(root === 'dist' && !existsSync(root))('keeps provider details out of ' + root, () => {
    const files = readdirSync(root, { recursive: true, withFileTypes: true }).filter(f => f.isFile());
    expect(files.length).toBeGreaterThan(0);
    for (const file of files) {
      const path = join(file.parentPath, file.name);
      const content = readFileSync(path, 'utf8');
      for (const token of ['LLM_API_KEY', 'generativelanguage.googleapis.com', 'api.openai.com',
        'api.anthropic.com', 'api.cloudflare.com', 'LLM_ACCOUNT_ID', 'CLASS_CODE', 'CLASS_TEACHER_PASSWORD', 'bundle-test-secret']) {
        expect(content.includes(token), path).toBe(false);
      }
    }
  });
}
