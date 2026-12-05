import * as Keychain from 'react-native-keychain';
import type { AuthSession } from '../api/types';

const SERVICE = 'com.familynest.auth';

/**
 * Persists the access and refresh tokens in the Keychain (iOS) or
 * Keystore-backed storage (Android). Items stay readable after the first
 * unlock so background location uploads can authenticate.
 */
export async function saveTokens(session: AuthSession): Promise<void> {
  const saved = await Keychain.setGenericPassword(
    'familynest',
    JSON.stringify(session),
    {
      service: SERVICE,
      accessible: Keychain.ACCESSIBLE.AFTER_FIRST_UNLOCK_THIS_DEVICE_ONLY,
    },
  );
  if (!saved) {
    throw new Error('Could not save the session to secure storage.');
  }
}

export async function loadTokens(): Promise<AuthSession | null> {
  const credentials = await Keychain.getGenericPassword({ service: SERVICE });
  if (!credentials) {
    return null;
  }

  try {
    const session = JSON.parse(credentials.password) as Partial<AuthSession>;
    return typeof session.accessToken === 'string' &&
      typeof session.refreshToken === 'string' &&
      typeof session.accessTokenExpiresAt === 'string' &&
      typeof session.refreshTokenExpiresAt === 'string'
      ? (session as AuthSession)
      : null;
  } catch {
    return null;
  }
}

export async function clearTokens(): Promise<void> {
  await Keychain.resetGenericPassword({ service: SERVICE });
}
