export type JoinProblem = 'code' | 'closed' | 'busy' | 'unavailable';

/** Puts a learner on the class's list, as the sign-in of the game does; null when it worked. */
export async function askToJoin(name: string, number: string, code: string): Promise<JoinProblem | null> {
  try {
    const response = await fetch('/api/join', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ learner: { name, number, code }, from: 'web' }),
    });
    if (response.ok) return null;
    // The page has checked name and number already.
    if (response.status === 401) return 'code';
    if (response.status === 404) return 'closed';
    return response.status === 429 ? 'busy' : 'unavailable';
  } catch {
    return 'unavailable';
  }
}
