import { DurableObject } from 'cloudflare:workers';
import assistant from '../netlify/functions/assistant';
import teacher from '../netlify/functions/class';
import { forgetOld } from '../netlify/functions/lib/classroom';
import type { WorkersAi } from '../netlify/functions/lib/provider';
import type { Store } from '../netlify/functions/lib/store';

/**
 * The website and its functions on Cloudflare (wrangler.jsonc). The model answers inside the same account, so this place
 * needs no API key: once deployed, the helper of the game is always on.
 */
interface Env {
  AI: WorkersAi;
  RECORDS: { getByName(name: string): Store };
}

/** The class records (#213) in the Worker's own small database. */
export class ClassRecords extends DurableObject {
  async keys(prefix: string) {
    return [...(await this.ctx.storage.list({ prefix })).keys()];
  }

  async read(key: string) {
    return await this.ctx.storage.get(key) ?? null;
  }

  async write(key: string, value: unknown) {
    await this.ctx.storage.put(key, value);
  }

  async remove(key: string) {
    await this.ctx.storage.delete(key);
  }
}

const records = (env: Env) => env.RECORDS.getByName('class');

export default {
  // Cloudflare serves the website's files itself and calls this for /api/ only.
  async fetch(req: Request, env: Env) {
    const host = { ip: req.headers.get('cf-connecting-ip') ?? 'unknown', ai: env.AI, store: records(env) };
    const { pathname } = new URL(req.url);
    if (pathname === '/api/assistant') return assistant(req, host);
    if (pathname === '/api/class') return teacher(req, host);
    return Response.json({ error: 'Not found.' }, { status: 404 });
  },

  // Once a day, as on Netlify: records older than 30 days go.
  async scheduled(_: unknown, env: Env) {
    await forgetOld(records(env), Date.now());
  },
};
