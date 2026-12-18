import type { Build, Evaluation } from '../domain/types';

export interface AssistantRequest extends Evaluation {
  build: Build;
  question?: string;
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
      body: JSON.stringify(input),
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
