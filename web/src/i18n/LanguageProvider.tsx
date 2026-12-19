import { useCallback, useEffect, useMemo, useState } from 'react';
import type { ReactNode } from 'react';
import { LanguageContext, STORAGE_KEY, storedLang, useI18n, useSetLang } from './language';
import { translators } from './translate';
import type { Lang } from './translate';

export function LanguageProvider({ children, initial }: { children: ReactNode; initial?: Lang }) {
  const [lang, setLangState] = useState<Lang>(() => initial ?? storedLang());

  useEffect(() => {
    document.documentElement.lang = lang;
    document.title = translators[lang].t('FlyZone Drone Builder');
  }, [lang]);

  const setLang = useCallback((next: Lang) => {
    setLangState(next);
    try {
      localStorage.setItem(STORAGE_KEY, next);
    } catch {
      // Private mode or blocked storage: the choice lasts until the page reloads.
    }
  }, []);

  const value = useMemo(() => ({ i18n: translators[lang], setLang }), [lang, setLang]);
  return <LanguageContext.Provider value={value}>{children}</LanguageContext.Provider>;
}

/** Switches to the other language. Its label is written in that language, so either reader can find it. */
export function LanguageSwitch() {
  const { lang } = useI18n();
  const setLang = useSetLang();
  const next: Lang = lang === 'tr' ? 'en' : 'tr';
  return (
    <button
      type="button"
      className="btn btn-secondary lang-switch"
      lang={next}
      aria-label={next === 'en' ? 'Switch to English' : 'Türkçeye geç'}
      onClick={() => setLang(next)}
    >
      {next === 'en' ? 'English' : 'Türkçe'}
    </button>
  );
}
