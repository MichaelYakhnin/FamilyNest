import { useSettingsStore } from '../settings/settingsStore';
import { en, type Strings } from './en';
import type { Language } from './language';
import { ru } from './ru';

export type { Language, Strings };
export { LANGUAGES } from './language';

const STRINGS: Record<Language, Strings> = { en, ru };

/** UI text in the chosen language; re-renders when the language changes. */
export function useStrings(): Strings {
  return STRINGS[useSettingsStore(state => state.language)];
}

/** UI text for code outside React (alerts, notifications, validation). */
export function getStrings(): Strings {
  return STRINGS[useSettingsStore.getState().language];
}

export const getLanguage = (): Language => useSettingsStore.getState().language;
