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

for (const root of ['src', 'dist']) {
  it.skipIf(root === 'dist' && !existsSync(root))('keeps provider details out of ' + root, () => {
    const files = readdirSync(root, { recursive: true, withFileTypes: true }).filter(f => f.isFile());
    expect(files.length).toBeGreaterThan(0);
    for (const file of files) {
      const path = join(file.parentPath, file.name);
      const content = readFileSync(path, 'utf8');
      for (const token of ['LLM_API_KEY', 'generativelanguage.googleapis.com', 'api.openai.com',
        'api.anthropic.com', 'bundle-test-secret']) {
        expect(content.includes(token), path).toBe(false);
      }
    }
  });
}
