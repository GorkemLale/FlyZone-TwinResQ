import { getStore } from '@netlify/blobs';

/** The little the class records need from a store. */
export interface Store {
  keys(prefix: string): Promise<string[]>;
  read(key: string): Promise<unknown>;
  write(key: string, value: unknown): Promise<void>;
  remove(key: string): Promise<void>;
}

// Netlify's own storage for this site: no further account and no key of ours.
function onNetlify(): Store {
  const blobs = getStore({ name: 'class', consistency: 'strong' });
  return {
    keys: async prefix => (await blobs.list({ prefix })).blobs.map(b => b.key),
    read: key => blobs.get(key, { type: 'json' }),
    write: async (key, value) => { await blobs.setJSON(key, value); },
    remove: key => blobs.delete(key),
  };
}

function inMemory(): Store {
  const values = new Map<string, string>();
  return {
    keys: async prefix => [...values.keys()].filter(k => k.startsWith(prefix)).sort(),
    read: async key => JSON.parse(values.get(key) ?? 'null') as unknown,
    write: async (key, value) => { values.set(key, JSON.stringify(value)); },
    remove: async key => { values.delete(key); },
  };
}

let memory: Store | null = null;

export const openStore = () => memory ?? onNetlify();

/** For `npm run dev` and tests: the records live until the process ends. */
export function keepInMemory(fresh = false) {
  if (fresh || !memory) memory = inMemory();
}

export function keepOnNetlify() {
  memory = null;
}
