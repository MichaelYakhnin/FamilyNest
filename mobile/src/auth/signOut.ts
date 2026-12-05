import { authApi } from '../api/endpoints';
import { stopTracking } from '../location/tracking';
import { unregisterDevice } from '../notifications/push';
import { queryClient } from '../queryClient';
import { clearSession, useAuthStore } from './session';

/**
 * Stops background tracking, removes this device's push registration,
 * revokes the refresh token on the server and forgets the local session.
 * Server-side steps are best effort so sign-out also works offline.
 */
export async function signOut(): Promise<void> {
  await stopTracking().catch(() => undefined);
  await unregisterDevice().catch(() => undefined);

  const session = useAuthStore.getState().session;
  if (session) {
    await authApi.logout(session.refreshToken).catch(() => undefined);
  }

  await clearSession();
  queryClient.clear();
}
