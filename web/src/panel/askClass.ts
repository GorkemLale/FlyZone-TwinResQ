import type { Sheet } from './results';

/** What /api/class answers (netlify/functions/lib/classroom.ts, Report). */
export interface ClassReport {
  code: string;
  perDay: number;
  webPerDay: number;
  keepDays: number;
  learners: {
    number: string;
    names: string[];
    played: boolean;
    today: number;
    total: number;
    unanswered: number;
    most: string;
    last: string;
  }[];
  web: { today: number; total: number };
  survey: Sheet[];
}

export type ClassProblem = 'password' | 'closed' | 'busy' | 'unavailable';

/** The password goes with every request and is kept nowhere. */
export async function askClass(password: string, erase?: 'learners' | 'survey'): Promise<ClassReport | ClassProblem> {
  try {
    const response = await fetch('/api/class', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ password, erase }),
    });
    if (response.status === 401) return 'password';
    if (response.status === 503) return 'closed';
    if (response.status === 429) return 'busy';
    return response.ok ? await response.json() as ClassReport : 'unavailable';
  } catch {
    return 'unavailable';
  }
}
