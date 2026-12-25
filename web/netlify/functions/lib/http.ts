import type { Host } from './host';
import { readBody } from './limits';

export function error(status: number, message: string) {
  return Response.json({ error: message }, { status });
}

export function addressOf(req: Request, host?: Host) {
  return host?.ip || req.headers.get('x-nf-client-connection-ip') || 'unknown';
}

/** The object in the body; null when it is no JSON or too much. */
export async function readObject(req: Request) {
  try {
    return Object(JSON.parse(await readBody(req) ?? '')) as Record<string, unknown>;
  } catch {
    return null;
  }
}
