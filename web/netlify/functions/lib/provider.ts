import type { buildPrompt } from './contract';

export interface Settings {
  provider: 'gemini' | 'openai' | 'anthropic';
  key: string;
  model: string;
}

export async function generate({ provider, key, model }: Settings, prompt: ReturnType<typeof buildPrompt>) {
  const { system, user } = prompt;
  const messages = [{ role: 'user', content: user }];
  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort(), 15000);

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
    const result = await post('https://api.anthropic.com/v1/messages',
      { 'x-api-key': key, 'anthropic-version': '2023-06-01' },
      { model, system, messages, max_tokens: 1500 });
    return result.content[0].text as string;
  } finally {
    clearTimeout(timer);
  }
}
