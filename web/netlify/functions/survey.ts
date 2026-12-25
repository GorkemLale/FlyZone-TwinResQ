import { classroom, knowsCode } from './lib/classroom';
import type { Host } from './lib/host';
import { addressOf, error, readObject } from './lib/http';
import { createLimiter, SCHOOL_PER_MINUTE } from './lib/limits';
import { openStore } from './lib/store';
import { keepSheet, validAnswers } from './lib/survey';

// The survey in the game. A sheet comes with the class code and without a name, so nobody can tell whose it is.
export const config = { path: '/api/survey' };
const allow = createLimiter();

export default async function survey(req: Request, context?: Host): Promise<Response> {
  if (req.method !== 'POST') return error(405, 'Please use POST.');
  const room = classroom(process.env);
  if (!room) return error(404, 'No class is set up.');
  if (!allow(addressOf(req, context), Date.now(), SCHOOL_PER_MINUTE)) return error(429, 'Please wait a minute.');
  const input = await readObject(req);
  if (!input) return error(400, 'Expected JSON.');
  if (!knowsCode(input.code, room)) return error(401, 'Wrong class code.');
  const answers = validAnswers(input.answers);
  if (!answers || typeof input.id !== 'string' || !/^[0-9a-f]{32}$/.test(input.id)) return error(400, 'Expected the answers of one sheet.');
  try {
    await keepSheet(context?.store ?? openStore(), input.id, answers, Date.now());
  } catch {
    return error(502, 'The answers could not be written.');
  }
  return Response.json({ ok: true });
}
