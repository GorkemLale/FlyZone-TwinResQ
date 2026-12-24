import { whole } from './classroom';
import type { buildPrompt } from './contract';

const PROVIDERS = ['gemini', 'openai', 'anthropic', 'cloudflare', 'ollama'] as const;

/** Workers AI as a Cloudflare Worker sees it: the model runs in the Worker's own account, so there is no key to keep. */
export interface WorkersAi {
  run(model: string, input: Record<string, unknown>, options: { signal: AbortSignal }): Promise<unknown>;
}

export interface Settings {
  provider: (typeof PROVIDERS)[number];
  key: string;
  model: string;
  /** Where a model on this computer listens (ollama only). */
  url: string;
  /** The Cloudflare account that runs the model (cloudflare only). */
  account: string;
  /** The model's direct line when our function itself runs on Cloudflare: then key and account stay empty. */
  ai?: WorkersAi;
  /** How many questions one internet address may ask in a minute. A school often has a single address for everybody. */
  perMinute: number;
}

const OLLAMA = 'http://127.0.0.1:11434';
// The web builder waits 20 s for an answer and the game 25 s; a small model on a laptop needs most of that.
const TIMEOUT_MS = { hosted: 15000, local: 19000 };

/** The provider chosen by the environment; null when the assistant is off or not completely set up. */
export function settings(env: Record<string, string | undefined>, ai?: WorkersAi): Settings | null {
  const provider = PROVIDERS.find(p => p === env.LLM_PROVIDER);
  const key = env.LLM_API_KEY?.trim() ?? '', model = env.LLM_MODEL?.trim() ?? '';
  const url = env.LLM_URL?.trim() || OLLAMA;
  const account = env.LLM_ACCOUNT_ID?.trim() ?? '';
  if (!provider || !model) return null;
  const perMinute = whole(env.LLM_PER_MINUTE, 10, 1000);
  if (provider === 'cloudflare' && ai) return { provider, key: '', model, url, account: '', ai, perMinute };
  // The account is part of the address, so it must be an account id and nothing else.
  if (provider === 'cloudflare' && !/^[0-9a-f]{32}$/i.test(account)) return null;
  // A model on this computer needs no key, and its questions must not leave the computer in plain text.
  if (!(provider === 'ollama' ? onThisComputer(url) : key)) return null;
  return { provider, key, model, url, account, perMinute };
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

export async function generate({ provider, key, model, url, account, ai }: Settings, prompt: ReturnType<typeof buildPrompt>) {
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
    if (provider === 'cloudflare') {
      const request = {
        messages: [{ role: 'system', content: system }, ...messages],
        response_format: { type: 'json_schema', json_schema: { name: 'reply', schema: replyShape(prompt) } },
        // Thinking first is on by default there and would use up the free daily allowance and the time.
        chat_template_kwargs: { enable_thinking: false },
        temperature: 0.2, max_completion_tokens: 700,
      };
      const result = ai
        ? await ai.run(model, request, { signal: controller.signal }) as { choices: { message: { content: string } }[] }
        : await post(`https://api.cloudflare.com/client/v4/accounts/${account}/ai/v1/chat/completions`,
          { Authorization: 'Bearer ' + key }, { model, ...request });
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
