import { describe, expect, it } from 'vitest';
import { average, centred, counts, csv, QUESTIONS, SCALE, total } from './results';
import type { Sheet } from './results';

const sheet = (answers: Record<string, string>, day = '2026-12-28'): Sheet => ({ day, answers });
const [fun] = QUESTIONS, best = QUESTIONS.find(q => q.id === 'best')!;

describe('the results of the survey', () => {
  it('counts each option in the order the game shows them, and leaves out what nobody answered', () => {
    const sheets = [sheet({ fun: '5', best: 'fly' }), sheet({ fun: '5' }), sheet({ fun: '2', best: 'quiz' }), sheet({ best: 'fly' })];
    expect(counts(sheets, fun)).toEqual([0, 1, 0, 0, 2]);
    expect(counts(sheets, best)).toEqual([0, 2, 0, 1, 0]);
    expect(total(counts([], fun))).toBe(0);
  });

  it('gives an average from 1 to 5, and none without answers', () => {
    expect(average([0, 1, 0, 0, 2])).toBe(4);
    expect(average([3, 0, 0, 0, 0])).toBe(1);
    expect(average([0, 0, 0, 0, 0])).toBeNull();
  });

  it('puts the middle of all bars at the same place, and uses the whole width', () => {
    const { middle, bars } = centred([[1, 1, 2, 4, 2], [0, 0, 0, 0, 7], [5, 0, 0, 0, 5], [0, 0, 0, 0, 0]]);
    for (const { start, parts } of bars) expect(start + parts[0] + parts[1] + parts[2] / 2).toBeCloseTo(middle);
    const ends = bars.map(({ start, parts }) => start + total(parts));
    expect(Math.min(...bars.slice(0, 3).map(b => b.start))).toBeCloseTo(0);
    expect(Math.max(...ends)).toBeCloseTo(100);
    expect(bars[3].parts).toEqual([0, 0, 0, 0, 0]);
    expect(centred([]).bars).toEqual([]);
  });

  it('writes a table that Excel opens with its columns apart', () => {
    const rows = csv([sheet({ fun: '5', best: 'search' }), sheet({ fun: '1' }, '2026-12-29')], 'tr', 'Gün').split('\r\n');
    expect(rows).toHaveLength(4);
    expect(rows[0].startsWith('\uFEFFGün;Oyunu sevdim.;')).toBe(true);
    expect(rows[1]).toBe('2026-12-28;5;;;;;Kayıp insanları bulmayı;');
    expect(rows[2]).toBe('2026-12-29;1;;;;;;');
    const change = QUESTIONS.find(q => q.id === 'change')!.choices!.find(c => c.id === 'nothing')!;
    expect(change.text.en).toContain(',');
    expect(csv([sheet({ change: 'nothing' })], 'en', 'Day')).toContain(`,"${change.text.en}"\r\n`);
  });

  it('rates on five steps in every language', () => {
    for (const words of Object.values(SCALE)) expect(new Set(words).size).toBe(5);
  });
});
