import catalog from '../../../data/parts/catalog.json';
import bank from '../../../data/quiz/bank.json';
import { answeredToday, classroom, enrolled, record, WEB, WEB_PER_DAY } from './lib/classroom';
import { buildPrompt, isGame, known, parseReply, validRequest } from './lib/contract';
import type { Host } from './lib/host';
import { createLimiter, readBody } from './lib/limits';
import { generate, settings } from './lib/provider';
import { openStore } from './lib/store';

export const config = { path: '/api/assistant' };
const allow = createLimiter();

// A class must not stop because its records cannot be read or written: the helper then answers without counting.
async function counting<T>(work: () => Promise<T>, otherwise: T) {
  try {
    return await work();
  } catch {
    console.error('The class records are unavailable.');
    return otherwise;
  }
}

function error(status: number, message: string) {
  return Response.json({ error: message }, { status });
}

export default async function assistant(req: Request, context?: Host): Promise<Response> {
  if (req.method !== 'POST') return error(405, 'Please use POST.');
  const llm = settings(process.env, context?.ai);
  if (!llm) {
    return error(503, 'The assistant is unavailable right now. Compatibility checks still work.');
  }
  const ip = context?.ip || req.headers.get('x-nf-client-connection-ip') || 'unknown';
  // The limit keeps an account from being used up by one address; a model on this computer costs nothing.
  if (llm.provider !== 'ollama' && !allow(ip, Date.now(), llm.perMinute)) return error(429, 'Please wait a minute before asking again.');

  let input: unknown, learner: unknown;
  try {
    const body = await readBody(req);
    if (body === null) return error(413, 'Request too large.');
    // Who asks is taken off first, so that it cannot reach the prompt.
    const { learner: sender, ...question } = Object(JSON.parse(body)) as Record<string, unknown>;
    [learner, input] = [sender, question];
  } catch {
    return error(400, 'Expected JSON.');
  }
  if (!validRequest(input) || !known(input, catalog.parts, bank.questions)) {
    return error(400, 'Invalid build, evaluation or question.');
  }
  const room = classroom(process.env);
  const game = isGame(input);
  const records = () => context?.store ?? openStore();
  const who = room && game ? enrolled(learner, room) : null;
  if (room && game && !who) return error(401, 'Please type your name, your school number and the class code.');
  if (room) {
    const used = await counting(() => answeredToday(records(), who?.number ?? WEB, Date.now()), 0);
    if (who && used >= room.perDay) return error(403, 'You have had all your answers for today.');
    if (!who && used >= WEB_PER_DAY) return error(429, 'The assistant has had many questions today.');
  }
  const count = async (answered: boolean) => {
    if (room) await counting(() => record(records(), who, isGame(input) ? input.ask : WEB, answered, Date.now()), undefined);
  };
  let reply: ReturnType<typeof parseReply>;
  try {
    const prompt = buildPrompt(input, catalog.parts, bank);
    reply = parseReply(await generate(llm, prompt), catalog.parts, prompt.candidates);
  } catch {
    await count(false);
    return error(502, 'The assistant could not answer right now.');
  }
  await count(true);
  return Response.json(reply);
}
