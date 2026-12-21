import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import App from '../App';
import catalogJson from '../../../data/parts/catalog.json';
import type { Catalog } from '../domain/types';
import { SLOTS } from '../domain/types';
import { fixtureCatalog } from '../test/fixtures';
import { DroneBuilder } from '../ui/DroneBuilder';
import { SLOT_LABELS } from '../ui/format';
import { LanguageProvider, STORAGE_KEY, ar, tr, translators } from '.';

const catalog = catalogJson as Catalog;

// English UI texts that read differently in the language. Texts that also occur in part names
// ("Frame", "Receiver") are left out: those names are catalog data and stay as they are.
const catalogText = catalog.parts.map(part => `${part.name} ${part.manufacturer}`).join('\n');
const englishOnly = (table: Readonly<Record<string, string>>): string[] => Object.entries(table)
  .filter(([en, text]) => en !== text && !en.includes('{') && en.length >= 4 && !catalogText.includes(en))
  .map(([en]) => en);

function shownText(): string {
  const labelled = [...document.querySelectorAll('[aria-label], [title]')]
    .flatMap(element => [element.getAttribute('aria-label'), element.getAttribute('title')]);
  return [document.body.textContent, ...labelled].join('\n');
}

describe.each([
  { lang: 'tr' as const, table: tr, remove: /^Çıkar/, counts: /hata|uyarı|bilgi/ },
  { lang: 'ar' as const, table: ar, remove: /^أزل/, counts: /^(الأخطاء|التحذيرات|المعلومات): / },
])('$lang builder', ({ lang, table, remove, counts }) => {
  it('leaves no English UI text on screen', async () => {
    const { t } = translators[lang];
    const english = englishOnly(table);
    expect(english.length).toBeGreaterThan(50);
    localStorage.setItem(STORAGE_KEY, lang);
    const user = userEvent.setup();
    render(<App />);
    expect(shownText().match(/Fly|Zone/)).toBeTruthy();
    expect(english.filter(en => shownText().includes(en))).toEqual([]);

    // Fill and break a build so findings, chips, metrics and every slot state show.
    await user.selectOptions(screen.getByLabelText(t('Load reference build')), catalog.referenceBuilds[0].id);
    for (const slot of SLOTS) {
      await user.click(screen.getByRole('tab', { name: (name: string) => name.startsWith(t(SLOT_LABELS[slot])) }));
      const buttons = within(screen.getByRole('tabpanel')).getAllByRole('button');
      const enabled = buttons.filter(button => !button.hasAttribute('disabled'));
      if (enabled.length) await user.click(enabled[enabled.length - 1]);
    }
    const frame = screen.getByRole('list', { name: t('Build slots') }).querySelector<HTMLElement>('[data-slot="frame"]');
    if (!frame) throw new Error('No frame slot');
    await user.click(within(frame).getByRole('button', { name: remove }));
    await user.click(screen.getAllByRole('button', { name: (name: string) => name.includes(t('Choose a part for the frame slot.')) })[0]);

    expect(screen.getAllByText(counts).length).toBeGreaterThan(0);
    expect(english.filter(en => shownText().includes(en))).toEqual([]);
  });
});

describe('Turkish builder', () => {
  it('shows findings, chips and metrics in Turkish', async () => {
    const user = userEvent.setup();
    render(<LanguageProvider initial="tr"><DroneBuilder catalog={fixtureCatalog} /></LanguageProvider>);
    await user.selectOptions(screen.getByLabelText('Hazır dron yükle'), 'fixture-good-build');

    const metrics = screen.getByRole('region', { name: 'Dronun Değerleri' });
    for (const value of ['1.720 g', '6.000 g', '3,49:1', '%29', '15,0 dk']) {
      expect(within(metrics).getByText(value)).toBeInTheDocument();
    }
    expect(screen.getByText('Bütün uyumluluk kontrollerinden geçti. Seçtiğin her parça birlikte çalışıyor.')).toBeInTheDocument();

    await user.click(screen.getByRole('tab', { name: /^Batarya/ }));
    await user.click(screen.getByRole('button', { name: 'batarya olarak Fixture 6S 5000 mAh tak' }));
    const finding = screen.getByRole('button', { name: /Batarya \(Fixture 6S 5000 mAh\) 6 hücreli/ });
    expect(within(finding).getByText('Hata')).toBeInTheDocument();
    expect(within(finding).getByText('Batarya')).toBeInTheDocument();
    expect(within(finding).getByText('Motorlar')).toBeInTheDocument();
    expect(screen.getByText('1 hata')).toBeInTheDocument();
  });

  it('explains an empty catalog in Turkish', () => {
    render(<LanguageProvider initial="tr"><DroneBuilder catalog={{ version: 1, parts: [], referenceBuilds: [] }} /></LanguageProvider>);
    expect(screen.getByText('Katalogda henüz parça yok.')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Sıfırla' })).toBeDisabled();
  });
});

describe('Arabic builder', () => {
  it('shows findings, chips and metrics in Arabic, with names and units in their own direction', async () => {
    const user = userEvent.setup();
    render(<LanguageProvider initial="ar"><DroneBuilder catalog={fixtureCatalog} /></LanguageProvider>);
    await user.selectOptions(screen.getByLabelText('حمّل درونًا جاهزًا'), 'fixture-good-build');

    const metrics = screen.getByRole('region', { name: 'أرقام درونك' });
    for (const value of ['\u20681,720\u2069 غ', '\u20683.49:1\u2069', '29%', '\u206815.0\u2069 دقيقة']) {
      expect(within(metrics).getByText(value)).toBeInTheDocument();
    }

    await user.click(screen.getByRole('tab', { name: /^البطارية/ }));
    await user.click(screen.getByRole('button', { name: 'تبديل \u2068بطارية\u2069: ركّب \u2068Fixture 6S 5000 mAh\u2069' }));
    const finding = screen.getByRole('button', { name: /في البطارية \u2068Fixture 6S 5000 mAh\u2069 عدد 6 خلايا/ });
    expect(within(finding).getByText('خطأ')).toBeInTheDocument();
    expect(within(finding).getByText('المحركات')).toBeInTheDocument();
    expect(screen.getByText('الأخطاء: 1')).toBeInTheDocument();
  });
});
