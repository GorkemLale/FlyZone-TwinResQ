import survey from '../../../../data/survey/questions.json';
import type { Store } from './store';

/**
 * What the learners think of the game: a few questions, answered with buttons. A sheet holds its day and the answers,
 * nothing else. The answers are in the key, so the panel reads no values.
 */
export interface Sheet {
  day: string;
  /** Question id → "1" to "5" on the scale, or the id of the choice. */
  answers: Record<string, string>;
}

const RATINGS = survey.scale.en.map((_, i) => String(i + 1));
const OPTIONS = new Map(survey.questions.map(q => [q.id, 'choices' in q ? q.choices!.map(c => c.id) : RATINGS]));

/** The answers this server knows; null when there is none. A game of another version may ask something else. */
export function validAnswers(value: unknown) {
  if (!value || typeof value !== 'object') return null;
  const known = Object.entries(value as Record<string, string>).filter(([id, answer]) => OPTIONS.get(id)?.includes(answer));
  return known.length ? Object.fromEntries(known) : null;
}

/** The game sends a sheet again when it did not hear back; by its random id it counts once. */
export async function keepSheet(store: Store, id: string, answers: Sheet['answers'], now: number) {
  if ((await store.keys(`survey/${id}/`)).length) return;
  const day = new Date(now).toISOString().slice(0, 10);
  await store.write(`survey/${id}/${day}/${Object.entries(answers).map(pair => pair.join('-')).join('_')}`, 1);
}

export async function sheets(store: Store): Promise<Sheet[]> {
  const all = (await store.keys('survey/')).map(key => {
    const [, , day, answers] = key.split('/');
    return { day, answers: Object.fromEntries(answers.split('_').map(pair => pair.split('-') as [string, string])) };
  });
  return all.sort((a, b) => a.day.localeCompare(b.day));
}
