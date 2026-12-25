/** The little of Cloudflare's runtime that the Worker uses. Its full types would be one more package. */
declare module 'cloudflare:workers' {
  export abstract class DurableObject {
    protected ctx: {
      storage: {
        list(options: { prefix: string }): Promise<Map<string, unknown>>;
        get(key: string): Promise<unknown>;
        put(key: string, value: unknown): Promise<void>;
        delete(key: string): Promise<boolean>;
      };
    };
    constructor(ctx: unknown, env: unknown);
  }
}
