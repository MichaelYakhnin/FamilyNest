import AsyncStorage from '@react-native-async-storage/async-storage';
import { create } from 'zustand';
import { createJSONStorage, persist } from 'zustand/middleware';
import { detectDeviceLanguage, type Language } from '../i18n/language';
import { DEFAULT_SERVER_URL } from './serverUrl';

interface SettingsState {
  serverUrl: string;
  /** UI language; defaults to the device language on first run. */
  language: Language;
  /** The user wants push notifications on this device. */
  notificationsEnabled: boolean;
  /** Server id of this device's push registration, used to remove it. */
  deviceRegistrationId: string | null;
  setServerUrl: (serverUrl: string) => void;
  setLanguage: (language: Language) => void;
  setNotificationsEnabled: (enabled: boolean) => void;
  setDeviceRegistrationId: (id: string | null) => void;
}

export const useSettingsStore = create<SettingsState>()(
  persist(
    set => ({
      serverUrl: DEFAULT_SERVER_URL,
      language: detectDeviceLanguage(),
      notificationsEnabled: true,
      deviceRegistrationId: null,
      setServerUrl: serverUrl => set({ serverUrl }),
      setLanguage: language => set({ language }),
      setNotificationsEnabled: notificationsEnabled =>
        set({ notificationsEnabled }),
      setDeviceRegistrationId: deviceRegistrationId =>
        set({ deviceRegistrationId }),
    }),
    {
      name: 'familynest.settings',
      storage: createJSONStorage(() => AsyncStorage),
      partialize: ({
        serverUrl,
        language,
        notificationsEnabled,
        deviceRegistrationId,
      }) => ({
        serverUrl,
        language,
        notificationsEnabled,
        deviceRegistrationId,
      }),
    },
  ),
);

export const getServerUrl = () => useSettingsStore.getState().serverUrl;

/** Resolves once persisted settings are loaded (also in headless tasks). */
export function waitForSettings(): Promise<void> {
  if (useSettingsStore.persist.hasHydrated()) {
    return Promise.resolve();
  }

  return new Promise(resolve => {
    const unsubscribe = useSettingsStore.persist.onFinishHydration(() => {
      unsubscribe();
      resolve();
    });
  });
}
