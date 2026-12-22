import type { buildPrompt } from './contract';

const PROVIDERS = ['gemini', 'openai', 'anthropic', 'ollama'] as const;

export interface Settings {
  provider: (typeof PROVIDERS)[number];
  key: string;
  model: string;
  /** Where a model on this computer listens (ollama only). */
  url: string;
}

const OLLAMA = 'http://127.0.0.1:11434';
// The web builder waits 20 s for an answer and the game 25 s; a small model on a laptop needs most of that.
const TIMEOUT_MS = { hosted: 15000, local: 19000 };

/** The provider chosen by the environment; null when the assistant is off or not completely set up. */
export function settings(env: Record<string, string | undefined>): Settings | null {
  const provider = PROVIDERS.find(p => p === env.LLM_PROVIDER);
  const key = env.LLM_API_KEY?.trim() ?? '', model = env.LLM_MODEL?.trim() ?? '';
  const url = env.LLM_URL?.trim() || OLLAMA;
  if (!provider || !model) return null;
  // A model on this computer needs no key, and its questions must not leave the computer in plain text.
  return (provider === 'ollama' ? onThisComputer(url) : key) ? { provider, key, model, url } : null;
}

function onThisComputer(url: string) {
  if (!URL.canParse(url)) return false;
  const { protocol, hostname } = new URL(url);
  return protocol === 'http:' && ['127.0.0.1', 'localhost', '[::1]'].includes(hostname);
}

// A small model keeps to a shape better than to a request for one: it can only name parts that are allowed.
function replyShape({ candidates, field }: ReturnType<typeof buildPrompt>) {
  const ids = candidates && [...candidates.keys()];
  return {
    type: 'object',
    properties: {
      [field]: field === 'steps'
        ? { type: 'array', minItems: 1, maxItems: 4, items: { type: 'string', minLength: 15 } }
        : { type: 'string', minLength: 40 },
      suggestions: {
        type: 'array',
        maxItems: ids ? Math.min(ids.length, 3) : 3,
        items: {
          type: 'object',
          properties: { partId: ids?.length ? { type: 'string', enum: ids } : { type: 'string' }, reason: { type: 'string' } },
          required: ['partId', 'reason'],
        },
      },
    },
    required: [field, 'suggestions'],
  };
}

export async function generate({ provider, key, model, url }: Settings, prompt: ReturnType<typeof buildPrompt>) {
  const { system, user } = prompt;
  const messages = [{ role: 'user', content: user }];
  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort(), provider === 'ollama' ? TIMEOUT_MS.local : TIMEOUT_MS.hosted);

  async function post(url: string, headers: Record<string, string>, body: unknown) {
    const response = await fetch(url, {
      method: 'POST',
      headers: { ...headers, 'Content-Type': 'application/json' },
      body: JSON.stringify(body),
      signal: controller.signal,
      redirect: 'error',
    });
    if (!response.ok) throw new Error('Provider unavailable');
    return response.json();
  }

  try {
    if (provider === 'gemini') {
      const result = await post(
        'https://generativelanguage.googleapis.com/v1beta/models/' + encodeURIComponent(model) + ':generateContent',
        { 'x-goog-api-key': key },
        {
          systemInstruction: { parts: [{ text: system }] },
          contents: [{ role: 'user', parts: [{ text: user }] }],
          generationConfig: { responseMimeType: 'application/json', maxOutputTokens: 1500 },
        },
      );
      return result.candidates[0].content.parts[0].text as string;
    }
    if (provider === 'openai') {
      const result = await post('https://api.openai.com/v1/chat/completions',
        { Authorization: 'Bearer ' + key },
        {
          model, messages: [{ role: 'system', content: system }, ...messages],
          response_format: { type: 'json_object' }, max_completion_tokens: 1500,
        });
      return result.choices[0].message.content as string;
    }
    if (provider === 'ollama') {
      const result = await post(new URL('/api/chat', url).href, {}, {
        model, messages: [{ role: 'system', content: system }, ...messages],
        format: replyShape(prompt), stream: false, think: false, keep_alive: '30m',
        options: { temperature: 0.2, num_ctx: 8192, num_predict: 700 },
      });
      return result.message.content as string;
    }
    const result = await post('https://api.anthropic.com/v1/messages',
      { 'x-api-key': key, 'anthropic-version': '2023-06-01' },
      { model, system, messages, max_tokens: 1500 });
    return result.content[0].text as string;
  } finally {
    clearTimeout(timer);
  }
}
