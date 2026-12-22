import catalog from '../../../data/parts/catalog.json';
import bank from '../../../data/quiz/bank.json';
import { buildPrompt, known, parseReply, validRequest } from './lib/contract';
import { createLimiter, readBody } from './lib/limits';
import { generate } from './lib/provider';

export const config = { path: '/api/assistant' };
const allow = createLimiter();

function error(status: number, message: string) {
  return Response.json({ error: message }, { status });
}

export default async function assistant(req: Request, context?: { ip: string }): Promise<Response> {
  if (req.method !== 'POST') return error(405, 'Please use POST.');
  const { LLM_PROVIDER: provider, LLM_API_KEY: key, LLM_MODEL: model } = process.env;
  if (!key?.trim() || !model?.trim() ||
      (provider !== 'gemini' && provider !== 'openai' && provider !== 'anthropic')) {
    return error(503, 'The assistant is unavailable right now. Compatibility checks still work.');
  }
  const ip = context?.ip || req.headers.get('x-nf-client-connection-ip') || 'unknown';
  if (!allow(ip, Date.now())) return error(429, 'Please wait a minute before asking again.');

  let input: unknown;
  try {
    const body = await readBody(req);
    if (body === null) return error(413, 'Request too large.');
    input = JSON.parse(body);
  } catch {
    return error(400, 'Expected JSON.');
  }
  if (!validRequest(input) || !known(input, catalog.parts, bank.questions)) {
    return error(400, 'Invalid build, evaluation or question.');
  }
  try {
    const prompt = buildPrompt(input, catalog.parts, bank.questions);
    const raw = await generate({ provider, key, model }, prompt);
    return Response.json(parseReply(raw, catalog.parts, prompt.candidates));
  } catch {
    return error(502, 'The assistant could not answer right now.');
  }
}
