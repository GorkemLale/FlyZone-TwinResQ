/** What /api/class answers (netlify/functions/lib/classroom.ts, Report). */
export interface ClassReport {
  perDay: number;
  webPerDay: number;
  keepDays: number;
  learners: {
    number: string;
    names: string[];
    today: number;
    total: number;
    unanswered: number;
    most: string;
    last: string;
  }[];
  web: { today: number; total: number };
}

export type ClassProblem = 'password' | 'closed' | 'busy' | 'unavailable';

/** The password goes with every request and is kept nowhere. */
export async function askClass(password: string, erase = false): Promise<ClassReport | ClassProblem> {
  try {
    const response = await fetch('/api/class', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(erase ? { password, erase } : { password }),
    });
    if (response.status === 401) return 'password';
    if (response.status === 503) return 'closed';
    if (response.status === 429) return 'busy';
    return response.ok ? await response.json() as ClassReport : 'unavailable';
  } catch {
    return 'unavailable';
  }
}
