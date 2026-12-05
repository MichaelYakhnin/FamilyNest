import axios, {
  AxiosError,
  type AxiosAdapter,
  type InternalAxiosRequestConfig,
} from 'axios';
import { api } from '../src/api/client';
import type { AuthSession } from '../src/api/types';
import {
  establishSession,
  refreshSession,
  useAuthStore,
} from '../src/auth/session';
import { loadTokens } from '../src/auth/tokenStorage';
import { useSettingsStore } from '../src/settings/settingsStore';

jest.mock('../src/api/retryPolicy', () => ({
  ...jest.requireActual('../src/api/retryPolicy'),
  retryDelayMs: () => 0,
}));

const inMinutes = (minutes: number) =>
  new Date(Date.now() + minutes * 60_000).toISOString();

const session = (accessToken: string, accessMinutes = 15): AuthSession => ({
  accessToken,
  refreshToken: `refresh-${accessToken}`,
  accessTokenExpiresAt: inMinutes(accessMinutes),
  refreshTokenExpiresAt: inMinutes(60 * 24),
  emailVerified: false,
});

type Handler = (config: InternalAxiosRequestConfig) => {
  status: number;
  data?: unknown;
};
const requests: InternalAxiosRequestConfig[] = [];

function serve(handler: Handler) {
  const adapter: AxiosAdapter = async config => {
    requests.push(config);
    const { status, data } = handler(config);
    const response = { status, data, statusText: '', headers: {}, config };
    if (status >= 400) {
      throw new AxiosError(
        'Request failed',
        String(status),
        config,
        null,
        response,
      );
    }
    return response;
  };
  api.defaults.adapter = adapter;
  axios.defaults.adapter = adapter; // used by refreshSession
}

const bearer = (config: InternalAxiosRequestConfig) =>
  String(config.headers?.Authorization ?? '').replace('Bearer ', '');

beforeEach(async () => {
  requests.length = 0;
  useSettingsStore.setState({ serverUrl: 'https://api.test' });
  await establishSession(session('old'));
});

it('sends the server URL and bearer token', async () => {
  serve(() => ({ status: 200, data: [] }));

  await api.get('/api/v1/families');

  expect(requests[0].baseURL).toBe('https://api.test');
  expect(bearer(requests[0])).toBe('old');
});

it('refreshes once and replays requests rejected with 401', async () => {
  serve(config => {
    if (config.url?.endsWith('/auth/refresh')) {
      return { status: 200, data: session('new') };
    }
    return bearer(config) === 'new'
      ? { status: 200, data: 'ok' }
      : { status: 401 };
  });

  const results = await Promise.all([api.get('/a'), api.get('/b')]);

  expect(results.map(result => result.data)).toEqual(['ok', 'ok']);
  expect(
    requests.filter(request => request.url?.endsWith('/auth/refresh')),
  ).toHaveLength(1);
  expect(useAuthStore.getState().session?.accessToken).toBe('new');
  expect((await loadTokens())?.accessToken).toBe('new');
});

it('refreshes proactively when the access token is about to expire', async () => {
  await establishSession(session('expiring', 0.5));
  serve(config =>
    config.url?.endsWith('/auth/refresh')
      ? { status: 200, data: session('fresh') }
      : { status: 200, data: bearer(config) },
  );

  const response = await api.get('/a');

  expect(response.data).toBe('fresh');
});

it('signs out when the refresh token is rejected', async () => {
  serve(() => ({ status: 401 }));

  await expect(api.get('/a')).rejects.toThrow();

  expect(useAuthStore.getState().status).toBe('signedOut');
  expect(await loadTokens()).toBeNull();
});

it('keeps the session when refresh fails because the server is unreachable', async () => {
  serve(config =>
    config.url?.endsWith('/auth/refresh') ? { status: 503 } : { status: 401 },
  );

  await expect(refreshSession()).rejects.toThrow();

  expect(useAuthStore.getState().status).toBe('signedIn');
});

it('retries transient failures of idempotent requests', async () => {
  let calls = 0;
  serve(() => (++calls < 3 ? { status: 503 } : { status: 200, data: 'ok' }));

  const response = await api.get('/a');

  expect(response.data).toBe('ok');
  expect(calls).toBe(3);
});

it('does not retry POST requests unless they opt in', async () => {
  let calls = 0;
  serve(() => {
    calls++;
    return { status: 503 };
  });

  await expect(api.post('/a', {})).rejects.toThrow();
  expect(calls).toBe(1);

  await expect(
    api.post('/a', {}, { retryNonIdempotent: true }),
  ).rejects.toThrow();
  expect(calls).toBe(4);
});

it('does not send tokens with sign-in requests', async () => {
  serve(() => ({ status: 200, data: session('x') }));

  await api.post('/api/v1/auth/login', {}, { skipAuth: true });

  expect(requests[0].headers?.Authorization).toBeUndefined();
});
