import axios, { AxiosError } from 'axios';
import { getValidAccessToken, refreshSession } from '../auth/session';
import { getServerUrl } from '../settings/settingsStore';
import { retryDelayMs, shouldRetry } from './retryPolicy';

declare module 'axios' {
  interface AxiosRequestConfig {
    /** Send without an Authorization header (sign-in, registration). */
    skipAuth?: boolean;
    /** Retry transient failures even though the method is not idempotent. */
    retryNonIdempotent?: boolean;
    retryAttempt?: number;
    authRetried?: boolean;
  }
}

const delay = (ms: number) =>
  new Promise<void>(resolve => setTimeout(resolve, ms));

export const api = axios.create({
  timeout: 15_000,
  headers: { Accept: 'application/json' },
});

api.interceptors.request.use(async config => {
  config.baseURL = getServerUrl();
  if (!config.skipAuth) {
    const token = await getValidAccessToken();
    if (token) {
      config.headers.Authorization = `Bearer ${token}`;
    }
  }
  return config;
});

api.interceptors.response.use(undefined, async (error: AxiosError) => {
  const config = error.config;
  if (!config) {
    throw error;
  }

  const status = error.response?.status;

  // The access token was rejected (for example revoked or clock skew):
  // refresh once and replay the request with the new token.
  if (status === 401 && !config.skipAuth && !config.authRetried) {
    config.authRetried = true;
    const token = await refreshSession();
    if (token) {
      return api(config);
    }
    throw error;
  }

  const attempt = config.retryAttempt ?? 0;
  if (
    shouldRetry({
      method: config.method,
      status,
      attempt,
      retryNonIdempotent: config.retryNonIdempotent,
      cancelled: axios.isCancel(error),
    })
  ) {
    config.retryAttempt = attempt + 1;
    await delay(retryDelayMs(attempt));
    return api(config);
  }

  throw error;
});
