import { classroom, forget, isKept, mayTeach, report } from './lib/classroom';
import type { Host } from './lib/host';
import { addressOf, error, readObject } from './lib/http';
import { createLimiter } from './lib/limits';
import { openStore } from './lib/store';

// The class panel (/panel) asks here who plays, who asked the helper how much (#213) and what the survey says.
export const config = { path: '/api/class' };
const allow = createLimiter();

export default async function teacher(req: Request, context?: Host): Promise<Response> {
  if (req.method !== 'POST') return error(405, 'Please use POST.');
  const room = classroom(process.env);
  if (!room || mayTeach('', process.env) === null) return error(503, 'No class is set up.');
  // Guessing the password stays slow; an open page asks once a minute.
  if (!allow(addressOf(req, context), Date.now(), 20)) return error(429, 'Please wait a minute.');
  const input = await readObject(req);
  if (!input) return error(400, 'Expected JSON.');
  if (!mayTeach(input.password, process.env)) return error(401, 'Wrong password.');
  try {
    const store = context?.store ?? openStore();
    if (isKept(input.erase)) await forget(store, input.erase);
    return Response.json(await report(store, room, Date.now()), { headers: { 'Cache-Control': 'no-store' } });
  } catch {
    return error(502, 'The records could not be read.');
  }
}
