/** Stands in for @netlify/blobs in the Worker (wrangler.jsonc): there the records come from ClassRecords. */
export function getStore(): never {
  throw new Error('Netlify storage exists only on Netlify.');
}
