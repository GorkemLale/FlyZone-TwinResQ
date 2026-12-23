import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, describe, expect, it, vi } from 'vitest';
import App from '../App';
import { LanguageProvider, missing } from '../i18n';
import type { Lang } from '../i18n';
import { TeacherPage } from './TeacherPage';
import type { ClassReport } from './askClass';

const report: ClassReport = {
  perDay: 12, webPerDay: 100, keepDays: 30, web: { today: 4, total: 9 },
  learners: [
    { number: '45', names: ['Mehmet T.'], today: 12, total: 30, unanswered: 1, most: 'fix', last: '2026-12-24T07:40:00Z' },
    { number: '123', names: ['Ayşe K.', 'Ali V.'], today: 9, total: 22, unanswered: 0, most: 'quiz', last: '2026-12-24T07:42:00Z' },
  ],
};

function serve(...answers: [number, unknown][]) {
  const fetch = vi.fn();
  for (const [status, body] of answers) fetch.mockResolvedValueOnce(Response.json(body, { status }));
  vi.stubGlobal('fetch', fetch);
  return fetch;
}

async function open(lang: Lang = 'tr') {
  const user = userEvent.setup();
  render(<LanguageProvider initial={lang}><TeacherPage /></LanguageProvider>);
  await user.type(document.querySelector('input')!, 'open-sesame{Enter}');
  return user;
}

afterEach(() => {
  vi.unstubAllGlobals();
  window.history.replaceState(null, '', '/');
});

describe('the teacher\'s page', () => {
  it('has an address of its own beside the builder', () => {
    window.history.replaceState(null, '', '/ogretmen');
    render(<App />);
    expect(screen.getByLabelText('Öğretmen şifresi')).toBeInTheDocument();
  });

  it('shows who asked how much, most first, and who used up the day', async () => {
    const fetch = serve([200, report]);
    await open();
    const [, first, second] = await screen.findAllByRole('row');
    expect(first).toHaveTextContent('45Mehmet T.12 / 12 · doldu301Nasıl düzeltirim?');
    expect(second).toHaveTextContent('123Ayşe K. / Ali V.9 / 12220Bilgi testi');
    expect(within(second).queryByText(/doldu/)).toBeNull();
    expect(screen.getByText('21')).toBeInTheDocument();
    expect(screen.getByText('4 / 100')).toBeInTheDocument();
    expect(JSON.parse(fetch.mock.calls[0][1].body)).toEqual({ password: 'open-sesame' });
    expect(JSON.stringify({ ...localStorage })).not.toContain('open-sesame');
  });

  it('says what is wrong instead of opening', async () => {
    serve([401, {}], [503, {}]);
    const user = await open();
    expect(await screen.findByRole('alert')).toHaveTextContent('Şifre yanlış.');
    await user.click(screen.getByRole('button', { name: 'Aç' }));
    expect(await screen.findByText(/henüz kurulmadı/)).toBeInTheDocument();
    expect(screen.queryByRole('table')).toBeNull();
  });

  it('deletes only after a second question', async () => {
    const fetch = serve([200, report], [200, { ...report, learners: [] }]);
    const user = await open();
    const confirm = vi.spyOn(window, 'confirm').mockReturnValueOnce(false).mockReturnValueOnce(true);
    await user.click(await screen.findByRole('button', { name: 'Bütün kayıtları sil' }));
    expect(fetch).toHaveBeenCalledTimes(1);
    await user.click(screen.getByRole('button', { name: 'Bütün kayıtları sil' }));
    expect(await screen.findByText('Henüz kimse yardımcıya soru sormadı.')).toBeInTheDocument();
    expect(JSON.parse(fetch.mock.calls[1][1].body)).toEqual({ password: 'open-sesame', erase: true });
    confirm.mockRestore();
  });

  it.each(['tr', 'ar', 'en'] as const)('has every text in %s', async lang => {
    missing.clear();
    serve([200, report]);
    await open(lang);
    await screen.findByRole('table');
    expect([...missing]).toEqual([]);
  });
});
