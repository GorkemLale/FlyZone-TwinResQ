import { classroom, enrolled, signIn } from './lib/classroom';
import type { Host } from './lib/host';
import { addressOf, error, readObject } from './lib/http';
import { createLimiter, SCHOOL_PER_MINUTE } from './lib/limits';
import { openStore } from './lib/store';

// The game's name card: a learner who signs in is on the class panel from then on, without an account or a password.
export const config = { path: '/api/join' };
const allow = createLimiter();

export default async function join(req: Request, context?: Host): Promise<Response> {
  if (req.method !== 'POST') return error(405, 'Please use POST.');
  const room = classroom(process.env);
  if (!room) return error(404, 'No class is set up.');
  if (!allow(addressOf(req, context), Date.now(), SCHOOL_PER_MINUTE)) return error(429, 'Please wait a minute.');
  const input = await readObject(req);
  if (!input) return error(400, 'Expected JSON.');
  const learner = enrolled(input.learner, room);
  if (!learner) return error(401, 'Please check your name, your school number and the class code.');
  try {
    await signIn(context?.store ?? openStore(), learner, Date.now());
  } catch {
    return error(502, 'The records could not be written.');
  }
  return Response.json({ ok: true });
}
