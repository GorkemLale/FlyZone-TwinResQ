import { useCallback, useLayoutEffect, useMemo, useState } from 'react';
import type { ReactNode } from 'react';
import { LanguageContext, STORAGE_KEY, storedLang, useI18n, useSetLang } from './language';
import { LANGS, translators } from './translate';
import type { Lang } from './translate';

export function LanguageProvider({ children, initial }: { children: ReactNode; initial?: Lang }) {
  const [lang, setLangState] = useState<Lang>(() => initial ?? storedLang());

  // Before the first paint, so an Arabic page does not flip from left to right.
  useLayoutEffect(() => {
    document.documentElement.lang = lang;
    document.documentElement.dir = translators[lang].dir;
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

const LANG_NAMES: Readonly<Record<Lang, string>> = { tr: 'Türkçe', en: 'English', ar: 'العربية' };

/** One button per language, each named in that language, so every reader can find their own. */
export function LanguageSwitch() {
  const { lang, t } = useI18n();
  const setLang = useSetLang();
  return (
    <div className="lang-switch" role="group" aria-label={t('Language')}>
      {LANGS.map(each => (
        <button
          key={each}
          type="button"
          className="lang-option"
          lang={each}
          aria-pressed={each === lang}
          onClick={() => setLang(each)}
        >
          {LANG_NAMES[each]}
        </button>
      ))}
    </div>
  );
}
