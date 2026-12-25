import { act, fireEvent, render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, describe, expect, it, vi } from 'vitest';
import App from '../App';
import { LanguageProvider, missing } from '../i18n';
import type { Lang } from '../i18n';
import { ClassPanel } from './ClassPanel';
import type { ClassReport } from './askClass';

const report: ClassReport = {
  code: 'TURNA-482', perDay: 12, webPerDay: 100, keepDays: 30, web: { today: 4, total: 9 },
  learners: [
    { number: '45', names: ['Mehmet T.'], played: true, today: 12, total: 30, unanswered: 1, most: 'fix', last: '2026-12-24T07:40:00Z' },
    { number: '123', names: ['Ayşe K.', 'Ali V.'], played: true, today: 9, total: 22, unanswered: 0, most: 'quiz', last: '2026-12-24T07:42:00Z' },
    { number: '7', names: ['Zeynep A.'], played: false, today: 0, total: 0, unanswered: 0, most: '', last: '2026-12-24T07:30:00Z' },
  ],
  survey: [
    { day: '2026-12-24', answers: { fun: '5', learned: '4', build: '2', fly: '3', again: '5', best: 'fly', change: 'missions' } },
    { day: '2026-12-24', answers: { fun: '4', learned: '4', build: '4', fly: '1', again: '5', best: 'fly', change: 'easier' } },
    { day: '2026-12-25', answers: { fun: '1', learned: '3', build: '5', fly: '5', again: '2', best: 'build', change: 'nothing' } },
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
  render(<LanguageProvider initial={lang}><ClassPanel /></LanguageProvider>);
  await user.type(document.querySelector('input')!, 'open-sesame{Enter}');
  return user;
}

const tile = (name: string) => screen.getAllByText(name).find(e => e.tagName === 'DT')!.nextElementSibling!.textContent;

afterEach(() => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
  vi.useRealTimers();
  window.history.replaceState(null, '', '/');
});

describe('the class panel', () => {
  it.each(['/panel', '/ogretmen', '/teacher/'])('opens at %s, beside the builder', address => {
    window.history.replaceState(null, '', address);
    render(<App />);
    expect(screen.getByLabelText('Öğretmen şifresi')).toBeInTheDocument();
    expect(document.title).toBe('Sınıf paneli · FlyZone');
  });

  it('is one click away from the builder', () => {
    render(<App />);
    expect(screen.getByRole('link', { name: 'Sınıf paneli' })).toHaveAttribute('href', '/panel');
  });

  it('shows the class at a glance', async () => {
    const fetch = serve([200, report]);
    await open();
    await screen.findByText('TURNA-482');
    expect(tile('Öğrenciler')).toBe('3');
    expect(tile('Anket cevabı')).toBe('3');
    expect(tile('“Oyunu sevdim”')).toBe('3,3 / 5');
    expect(tile('Yardımcı, bugün')).toBe('21');
    expect(JSON.parse(fetch.mock.calls[0][1].body)).toEqual({ password: 'open-sesame' });
    expect(JSON.stringify({ ...localStorage })).not.toContain('open-sesame');
  });

  it('lists who plays, who asked how much, and who used up the day', async () => {
    serve([200, report]);
    await open();
    const table = await screen.findByRole('table', { name: (_, element) => element.textContent!.includes('Okul numarası') });
    const [, first, second, third] = within(table).getAllByRole('row');
    expect(first).toHaveTextContent(/^45Mehmet T\.evet.+12 \/ 12 · doldu301Nasıl düzeltirim\?$/);
    expect(second).toHaveTextContent(/^123Ayşe K\. \/ Ali V\.evet.+9 \/ 12220Bilgi testi$/);
    expect(third).toHaveTextContent(/^7Zeynep A\.henüz değil.+0 \/ 1200$/);
    expect(screen.getByText('3 öğrenci kayıtlı, 2 öğrenci oyuna girdi')).toBeInTheDocument();
    expect(screen.getByText(/bugün 100 cevaptan 4 tanesini/)).toBeInTheDocument();
  });

  it('shows the survey, for all days or one', async () => {
    serve([200, report]);
    const user = await open();
    const survey = await screen.findByRole('region', { name: 'Öğrenciler ne düşünüyor' });
    const fun = () => within(survey).getByText('Oyunu sevdim.', { selector: '.rating-text' }).parentElement!;
    expect(within(fun()).getByRole('img')).toHaveAccessibleName('Hiç: 1, Pek değil: 0, Şöyle böyle: 0, Evet: 1, Evet, çok: 1');
    expect(fun()).toHaveTextContent('3,3');
    const best = within(survey).getByRole('heading', { name: 'En çok neyi sevdin?' }).parentElement!;
    expect(within(best).getAllByRole('listitem').slice(0, 2).map(li => li.textContent)).toEqual(['Uçmayı2%67 Uçmayı', 'Dronu kurmayı1%33 Dronu kurmayı']);

    await user.selectOptions(within(survey).getByLabelText('Gün'), '25.12.2026');
    expect(within(survey).getByText(/^1 cevap\./)).toBeInTheDocument();
    expect(fun()).toHaveTextContent('1,0');
    expect(tile('Anket cevabı'), 'the tiles are about the whole class').toBe('3');
  });

  it('gives the answers as a file for Excel', async () => {
    serve([200, report]);
    const user = await open();
    let file: Blob | null = null, name = '';
    vi.stubGlobal('URL', Object.assign(URL, { createObjectURL: (blob: Blob) => { file = blob; return 'blob:x'; }, revokeObjectURL: () => {} }));
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) { name = this.download; });
    await user.click(await screen.findByRole('button', { name: 'Excel için indir' }));
    expect(name).toBe('flyzone-2026-12-25.csv');
    expect(file!.size).toBeGreaterThan(300);
  });

  it('says what is wrong instead of opening', async () => {
    serve([401, {}], [503, {}]);
    const user = await open();
    expect(await screen.findByRole('alert')).toHaveTextContent('Şifre yanlış.');
    await user.click(screen.getByRole('button', { name: 'Aç' }));
    expect(await screen.findByText(/henüz kurulmadı/)).toBeInTheDocument();
    expect(screen.queryByRole('table')).toBeNull();
  });

  it('deletes the learners or the survey, and only after a second question', async () => {
    const fetch = serve([200, report], [200, { ...report, learners: [] }], [200, { ...report, learners: [], survey: [] }]);
    const user = await open();
    vi.spyOn(window, 'confirm').mockReturnValueOnce(false).mockReturnValue(true);
    await user.click(await screen.findByRole('button', { name: 'Öğrenci kayıtlarını sil' }));
    expect(fetch).toHaveBeenCalledTimes(1);
    await user.click(screen.getByRole('button', { name: 'Öğrenci kayıtlarını sil' }));
    expect(await screen.findByText(/Henüz kaydolan yok/)).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Anket cevaplarını sil' }));
    expect(await screen.findByText(/Henüz kimse anketi doldurmadı/)).toBeInTheDocument();
    expect(fetch.mock.calls.map(call => JSON.parse(call[1].body).erase)).toEqual([undefined, 'learners', 'survey']);
  });

  it('asks again every minute, but not while nobody looks', async () => {
    vi.useFakeTimers();
    const fetch = vi.fn(async () => Response.json(report));
    vi.stubGlobal('fetch', fetch);
    render(<LanguageProvider initial="tr"><ClassPanel /></LanguageProvider>);
    fireEvent.change(document.querySelector('input')!, { target: { value: 'open-sesame' } });
    const pass = (ms: number) => act(() => vi.advanceTimersByTimeAsync(ms));
    fireEvent.submit(document.querySelector('form')!);
    await pass(100);
    await pass(60_000);
    expect(fetch).toHaveBeenCalledTimes(2);
    const hidden = vi.spyOn(document, 'hidden', 'get').mockReturnValue(true);
    await pass(180_000);
    expect(fetch).toHaveBeenCalledTimes(2);
    hidden.mockReturnValue(false);
    await pass(60_000);
    expect(fetch).toHaveBeenCalledTimes(3);
  });

  it.each(['tr', 'ar', 'en'] as const)('has every text in %s', async lang => {
    missing.clear();
    serve([200, report], [200, { ...report, learners: [], survey: [] }]);
    await open(lang);
    await screen.findByText(/TURNA-482/);
    expect([...missing]).toEqual([]);
  });
});
