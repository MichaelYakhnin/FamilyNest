import { useEffect } from 'react';
import { useLocationSharing } from '../family/queries';
import { useSettingsStore } from '../settings/settingsStore';
import { startTracking, stopTracking } from './tracking';

/**
 * Runs background tracking while the user is in a family and sharing is not
 * paused. Mounted with the signed-in app; sign-out stops tracking itself.
 */
export function useTrackingLifecycle(): void {
  const sharing = useLocationSharing();
  const paused = sharing.data?.paused;
  // Starting again with a new language updates the Android notification text.
  const language = useSettingsStore(state => state.language);

  useEffect(() => {
    if (paused === undefined) {
      return;
    }
    (paused ? stopTracking() : startTracking()).catch(() => undefined);
  }, [paused, language]);
}
