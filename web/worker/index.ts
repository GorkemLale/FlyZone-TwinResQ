import { DurableObject } from 'cloudflare:workers';
import assistant from '../netlify/functions/assistant';
import teacher from '../netlify/functions/class';
import join from '../netlify/functions/join';
import survey from '../netlify/functions/survey';
import type { Host } from '../netlify/functions/lib/host';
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

const functions = new Map<string, (req: Request, host: Host) => Promise<Response>>(
  Object.entries({ '/api/assistant': assistant, '/api/class': teacher, '/api/join': join, '/api/survey': survey }));

export default {
  // Cloudflare serves the website's files itself and calls this for /api/ only.
  async fetch(req: Request, env: Env) {
    const answer = functions.get(new URL(req.url).pathname);
    return answer ? await answer(req, { ip: req.headers.get('cf-connecting-ip') ?? 'unknown', ai: env.AI, store: records(env) })
      : Response.json({ error: 'Not found.' }, { status: 404 });
  },

  // Once a day, as on Netlify: records older than 30 days go.
  async scheduled(_: unknown, env: Env) {
    await forgetOld(records(env), Date.now());
  },
};
