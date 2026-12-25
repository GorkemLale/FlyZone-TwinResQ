import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, describe, expect, it, vi } from 'vitest';
import App from '../App';
import { NAME_LIMIT, NUMBER_LIMIT, readName, readNumber } from '../domain/learner';
import { LanguageProvider, missing } from '../i18n';
import type { Lang } from '../i18n';
import { JoinPage } from './JoinPage';

const NAME = 'Adın ve soyadının ilk harfi', NUMBER = 'Okul numaran', CODE = 'Sınıf kodu (öğretmeninde var)';

function serve(...answers: (number | Error)[]) {
  const fetch = vi.fn();
  for (const answer of answers) {
    if (typeof answer === 'number') fetch.mockResolvedValueOnce(Response.json({}, { status: answer }));
    else fetch.mockRejectedValueOnce(answer);
  }
  vi.stubGlobal('fetch', fetch);
  return fetch;
}

function open(lang: Lang = 'tr') {
  render(<LanguageProvider initial={lang}><JoinPage /></LanguageProvider>);
  return userEvent.setup();
}

async function fill(user: ReturnType<typeof userEvent.setup>, name: string, number: string, code: string) {
  for (const [field, text] of [[screen.getByLabelText(NAME), name], [screen.getByLabelText(NUMBER), number], [screen.getByLabelText(CODE), code]] as const) {
    await user.clear(field);
    if (text) await user.type(field, text);
  }
  await user.click(screen.getByRole('button', { name: 'Kaydol' }));
}

afterEach(() => {
  vi.unstubAllGlobals();
  window.history.replaceState(null, '', '/');
});

describe('the registration page', () => {
  it.each(['/kayit', '/katil', '/join/'])('opens at %s', address => {
    window.history.replaceState(null, '', address);
    render(<App />);
    expect(screen.getByRole('heading', { level: 1, name: 'Öğrenci kaydı' })).toBeInTheDocument();
    expect(document.title).toBe('Öğrenci kaydı · FlyZone');
  });

  it('is one click away from the builder and from the panel', () => {
    for (const address of ['/', '/panel']) {
      window.history.replaceState(null, '', address);
      const { unmount } = render(<App />);
      expect(screen.getByRole('link', { name: 'Öğrenci kaydı' }), address).toHaveAttribute('href', '/kayit');
      unmount();
    }
  });

  it('puts a learner on the list and shows what to type in the game', async () => {
    const fetch = serve(200);
    const user = open();
    await fill(user, '  ayşe   k. ', '١٢٣', ' TURNA-482 ');
    const done = await screen.findByRole('heading', { name: /Kaydın tamam, ayşe k\.!/ });
    expect(done).toHaveFocus();
    expect(fetch).toHaveBeenCalledTimes(1);
    expect(fetch.mock.calls[0][0]).toBe('/api/join');
    expect(JSON.parse(fetch.mock.calls[0][1].body)).toEqual({ learner: { name: 'ayşe k.', number: '123', code: 'TURNA-482' }, from: 'web' });
    expect([...done.parentElement!.querySelectorAll('dd')].map(value => value.textContent)).toEqual(['ayşe k.', '123', 'TURNA-482']);
    expect(JSON.stringify({ ...localStorage })).not.toMatch(/ayşe|123|TURNA/);
  });

  it('is empty again for the next learner, but for the code of the class', async () => {
    serve(200);
    const user = open();
    await fill(user, 'Ayşe K.', '123', 'TURNA-482');
    await user.click(await screen.findByRole('button', { name: 'Başka bir öğrenci kaydolsun' }));
    expect([NAME, NUMBER, CODE].map(label => screen.getByLabelText<HTMLInputElement>(label).value)).toEqual(['', '', 'TURNA-482']);
    expect(screen.getByLabelText(NAME)).toHaveFocus();
  });

  it.each([
    ['A', '123', 'x', NAME, 'Adını harflerle yaz, örneğin Ayşe K.'],
    ['Ayşe K.', '12a', 'x', NUMBER, 'Okul numaranı yalnızca rakamlarla yaz.'],
    ['Ayşe K.', '123', '', CODE, 'Sınıf kodu doğru değil. Öğretmenine sor.'],
  ])('sends nothing for "%s", "%s", "%s" and goes to the field', async (name, number, code, label, message) => {
    const fetch = serve();
    const user = open();
    await fill(user, name, number, code);
    expect(screen.getByRole('alert')).toHaveTextContent(message);
    expect(screen.getByLabelText(label)).toHaveFocus();
    expect(screen.getByLabelText(label)).toHaveAccessibleDescription(message);
    expect(fetch).not.toHaveBeenCalled();
  });

  it.each<[number | Error, RegExp]>([
    [401, /^Sınıf kodu doğru değil/], [404, /^Kayıt henüz açılmadı/], [429, /^Şu anda çok kişi kaydoluyor/], [502, /^Olmadı/],
    [new TypeError('Failed to fetch'), /^Olmadı/],
  ])('says what is wrong after %s, keeps what was typed and lets the learner try again', async (answer, message) => {
    const fetch = serve(answer, 200);
    const user = open();
    await fill(user, 'Ayşe K.', '123', 'TURNA-482');
    expect(await screen.findByRole('alert')).toHaveTextContent(message);
    expect(screen.getByLabelText(NAME)).toHaveValue('Ayşe K.');
    await user.click(screen.getByRole('button', { name: 'Kaydol' }));
    expect(await screen.findByText(/Kaydın tamam/)).toBeInTheDocument();
    expect(fetch).toHaveBeenCalledTimes(2);
  });

  it('tells how to play: open the game, sign in, build and fly', () => {
    open();
    expect(document.body, 'a phone does not open its keyboard over the page').toHaveFocus();
    const steps = within(screen.getByRole('region', { name: 'Nasıl oynayacaksın?' }));
    expect(steps.getAllByRole('heading', { level: 3 }).map(step => step.textContent)).toEqual(['Oyunu aç', 'Giriş yap', 'Dronunu kur ve uçur']);
    expect(steps.getByRole('link', { name: 'FlyZone Dron Atölyesi' })).toHaveAttribute('href', '/');
  });

  it('gives the game to learners at home, without an account', () => {
    open();
    const download = screen.getByRole('link', { name: 'Evde oynamak için indir' });
    // The code's own repository would ask for a login while it is private.
    expect(download).toHaveAttribute('href', 'https://github.com/GorkemLale/FlyZone-TwinResQ-indir/releases/latest/download/FlyZone-TwinResQ.exe');
    expect(download.nextElementSibling).toHaveTextContent(/büyüğüne sor.*Ek bilgi.*Yine de çalıştır/);
  });

  it.each(['tr', 'ar', 'en'] as const)('has every text in %s', async lang => {
    missing.clear();
    serve(401, 404, 429, 502, 200);
    const user = open(lang);
    const send = () => user.click(document.querySelector('button[type=submit]')!);
    const [name, number, code] = document.querySelectorAll('input');
    for (const [field, text] of [[name, 'Li'], [number, '1'], [code, 'x']] as const) {
      await send();
      await user.type(field, text);
    }
    for (let i = 0; i < 5; i++) await send();
    expect(await screen.findByText(/✓/)).toBeInTheDocument();
    expect([...missing]).toEqual([]);
  });
});

describe('a name and a number', () => {
  it('are read as the game reads them', () => {
    expect(['Li', ' Işıl  Ö. ', "O'Neil J.", 'محمد ع.'].map(readName)).toEqual(['Li', 'Işıl Ö.', "O'Neil J.", 'محمد ع.']);
    expect([null, 7, 'A', '<b>x</b>', '1 Ali', 'x'.repeat(NAME_LIMIT + 1)].map(readName)).toEqual([null, null, null, null, null, null]);
    expect(['7', ' 123 ', '١٢٣', '۱۲۳', '0'.repeat(NUMBER_LIMIT)].map(readNumber)).toEqual(['7', '123', '123', '123', '0'.repeat(NUMBER_LIMIT)]);
    expect([null, 123, '', '12a', '1/2', '1 2', '1'.repeat(NUMBER_LIMIT + 1)].map(readNumber)).toEqual([null, null, null, null, null, null, null]);
  });
});
