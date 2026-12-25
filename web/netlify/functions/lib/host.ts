import type { WorkersAi } from './provider';
import type { Store } from './store';

/** What the place a function runs in hands over: Netlify only the caller's address, a Cloudflare Worker its AI and records too. */
export interface Host {
  ip: string;
  ai?: WorkersAi;
  store?: Store;
}
