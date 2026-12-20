import { createContext, useContext } from 'react';
import { DEFAULT_LANG, LANGS, translators } from './translate';
import type { Lang, Translator } from './translate';

export const STORAGE_KEY = 'flyzone.lang';

/** The language saved on this browser, or Turkish. */
export function storedLang(): Lang {
  try {
    const value = localStorage.getItem(STORAGE_KEY);
    return LANGS.find(lang => lang === value) ?? DEFAULT_LANG;
  } catch {
    return DEFAULT_LANG;
  }
}

interface LanguageState {
  i18n: Translator;
  setLang: (lang: Lang) => void;
}

// Without a provider (component tests), the UI is English and cannot switch.
export const LanguageContext = createContext<LanguageState>({ i18n: translators.en, setLang: () => {} });

export function useI18n(): Translator {
  return useContext(LanguageContext).i18n;
}

export function useSetLang(): (lang: Lang) => void {
  return useContext(LanguageContext).setLang;
}
