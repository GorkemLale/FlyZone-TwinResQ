/** Cloudflare's runtime for the tests (vite.config.ts): the database of a Durable Object is a Map. */
export class DurableObject {
  protected ctx = { storage: fakeStorage() };
}

function fakeStorage() {
  const values = new Map<string, unknown>();
  return {
    list: async ({ prefix }: { prefix: string }) => new Map([...values].filter(([key]) => key.startsWith(prefix)).sort()),
    get: async (key: string) => values.get(key),
    put: async (key: string, value: unknown) => { values.set(key, value); },
    delete: async (key: string) => values.delete(key),
  };
}
