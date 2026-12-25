/** Sign-ins and survey sheets from one internet address: a whole school often has a single one. */
export const SCHOOL_PER_MINUTE = 200;

// Best effort per warm function instance. Fixed windows expire in insertion order.
export function createLimiter() {
  const windows = new Map<string, { expires: number; count: number }>();
  return (ip: string, now: number, perMinute = 10) => {
    for (const [address, entry] of windows) {
      if (entry.expires > now) break;
      windows.delete(address);
    }
    const entry = windows.get(ip);
    if (entry) return ++entry.count <= perMinute;
    if (windows.size >= 10000) return false;
    windows.set(ip, { expires: now + 60000, count: 1 });
    return true;
  };
}

export async function readBody(req: Request) {
  const limit = 20 * 1024;
  if (Number(req.headers.get('content-length')) > limit) return null;
  const reader = req.body?.getReader();
  if (!reader) return '';
  const buffer = new Uint8Array(limit);
  let size = 0;
  while (true) {
    const { value, done } = await reader.read();
    if (done) return new TextDecoder().decode(buffer.subarray(0, size));
    if (size + value.length > limit) {
      void reader.cancel().catch(() => {});
      return null;
    }
    buffer.set(value, size);
    size += value.length;
  }
}
