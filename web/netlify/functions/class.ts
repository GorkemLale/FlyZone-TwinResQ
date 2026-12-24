import { classroom, forgetEverything, mayTeach, report } from './lib/classroom';
import type { Host } from './lib/host';
import { createLimiter, readBody } from './lib/limits';
import { openStore } from './lib/store';

// The teacher's page (/ogretmen) asks here who asked the helper how much (#213).
export const config = { path: '/api/class' };
const allow = createLimiter();

function error(status: number, message: string) {
  return Response.json({ error: message }, { status });
}

export default async function teacher(req: Request, context?: Host): Promise<Response> {
  if (req.method !== 'POST') return error(405, 'Please use POST.');
  const room = classroom(process.env);
  if (!room || mayTeach('', process.env) === null) return error(503, 'No class is set up.');
  const ip = context?.ip || req.headers.get('x-nf-client-connection-ip') || 'unknown';
  // Guessing the password stays slow; the open page asks four times a minute.
  if (!allow(ip, Date.now(), 20)) return error(429, 'Please wait a minute.');
  let input: Record<string, unknown>;
  try {
    input = Object(JSON.parse(await readBody(req) ?? '')) as Record<string, unknown>;
  } catch {
    return error(400, 'Expected JSON.');
  }
  if (!mayTeach(input.password, process.env)) return error(401, 'Wrong password.');
  try {
    const store = context?.store ?? openStore();
    if (input.erase === true) await forgetEverything(store);
    return Response.json(await report(store, room, Date.now()), { headers: { 'Cache-Control': 'no-store' } });
  } catch {
    return error(502, 'The records could not be read.');
  }
}
