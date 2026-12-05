import axios from 'axios';
import { create } from 'zustand';
import type { AuthSession } from '../api/types';
import { getServerUrl } from '../settings/settingsStore';
import { getJwtSubject } from './jwt';
import { clearTokens, loadTokens, saveTokens } from './tokenStorage';

/** Refresh the access token when it expires within this window. */
const REFRESH_MARGIN_MS = 60_000;

type AuthStatus = 'restoring' | 'signedOut' | 'signedIn';

interface AuthState {
  status: AuthStatus;
  session: AuthSession | null;
  userId: string | null;
}

export const useAuthStore = create<AuthState>()(() => ({
  status: 'restoring',
  session: null,
  userId: null,
}));

const setSignedIn = (session: AuthSession) =>
  useAuthStore.setState({
    status: 'signedIn',
    session,
    userId: getJwtSubject(session.accessToken),
  });

/** Loads a stored session at startup; expired refresh tokens sign the user out. */
export async function restoreSession(): Promise<void> {
  const session = await loadTokens().catch(() => null);
  if (session && Date.parse(session.refreshTokenExpiresAt) > Date.now()) {
    setSignedIn(session);
  } else {
    await clearSession();
  }
}

export async function establishSession(session: AuthSession): Promise<void> {
  await saveTokens(session);
  setSignedIn(session);
}

/** Forgets the local session. Use signOut() to also revoke it on the server. */
export async function clearSession(): Promise<void> {
  useAuthStore.setState({ status: 'signedOut', session: null, userId: null });
  await clearTokens().catch(() => undefined);
}

let pendingRefresh: Promise<string | null> | null = null;

/**
 * Exchanges the refresh token for a new session. Concurrent callers share one
 * request. Resolves to the new access token, or null when the session is no
 * longer valid (the user is then signed out). Network failures reject and
 * keep the session.
 */
export function refreshSession(): Promise<string | null> {
  pendingRefresh ??= (async () => {
    const current = useAuthStore.getState().session;
    if (!current) {
      return null;
    }

    try {
      const response = await axios.post<AuthSession>(
        `${getServerUrl()}/api/v1/auth/refresh`,
        { refreshToken: current.refreshToken },
        { timeout: 15_000 },
      );
      await establishSession(response.data);
      return response.data.accessToken;
    } catch (error) {
      if (axios.isAxiosError(error) && error.response?.status === 401) {
        await clearSession();
        return null;
      }
      throw error;
    }
  })().finally(() => {
    pendingRefresh = null;
  });

  return pendingRefresh;
}

/** Returns an access token that is valid for at least a minute, refreshing if needed. */
export async function getValidAccessToken(): Promise<string | null> {
  const session = useAuthStore.getState().session;
  if (!session) {
    return null;
  }

  if (
    Date.parse(session.accessTokenExpiresAt) - Date.now() >
    REFRESH_MARGIN_MS
  ) {
    return session.accessToken;
  }

  return refreshSession();
}
