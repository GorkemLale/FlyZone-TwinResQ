import type { Build, Finding, Metrics } from '../domain/types';
import type { Lang } from '../i18n';

/** A finding as the assistant sees it: the English message, without the template used for translation. */
export type AssistantFinding = Omit<Finding, 'template' | 'args'>;

export interface AssistantRequest {
  build: Build;
  findings: AssistantFinding[];
  metrics: Metrics;
  question?: string;
  /** The language the answer should be written in; English when missing. */
  language?: Lang;
}

export interface AssistantReply {
  answer: string;
  suggestions: { partId: string; reason: string }[];
}

export class AssistantError extends Error {
  readonly code: 'network' | 'unavailable' | 'rate-limited' | 'invalid-response';

  constructor(code: AssistantError['code']) {
    super(code);
    this.code = code;
  }
}

export async function askAssistant(input: AssistantRequest): Promise<AssistantReply> {
  let response: Response;
  try {
    response = await fetch('/api/assistant', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      // The assistant reads the English messages; templates only serve the UI's translation.
      body: JSON.stringify({
        ...input,
        findings: input.findings.map(({ ruleId, severity, message, slots, partIds }) =>
          ({ ruleId, severity, message, slots, partIds })),
      }),
      signal: AbortSignal.timeout(20000),
    });
  } catch {
    throw new AssistantError('network');
  }
  if (response.status === 429) throw new AssistantError('rate-limited');
  if (!response.ok) throw new AssistantError('unavailable');
  const data = await response.json().catch(() => null);
  if (typeof data?.answer !== 'string' || !Array.isArray(data.suggestions) ||
      !data.suggestions.every((s: Partial<AssistantReply['suggestions'][number]> | null) =>
        typeof s?.partId === 'string' && typeof s.reason === 'string')) {
    throw new AssistantError('invalid-response');
  }
  return data;
}
