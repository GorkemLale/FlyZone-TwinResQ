import { forgetOld } from './lib/classroom';
import { openStore } from './lib/store';

// Once a day: the class records older than 30 days go (#213).
export const config = { schedule: '@daily' };

export default async function forget() {
  await forgetOld(openStore(), Date.now());
}
