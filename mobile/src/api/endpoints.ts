import { api } from './client';
import type {
  AuthSession,
  DeviceRegistration,
  Family,
  FamilyInvitation,
  LatestLocation,
  LocationHistoryPoint,
  LocationSharing,
  LocationUpload,
  Place,
  PlaceInput,
} from './types';

interface Credentials {
  email: string;
  password: string;
}

export const authApi = {
  register: async (credentials: Credentials) =>
    (
      await api.post<AuthSession>('/api/v1/auth/register', credentials, {
        skipAuth: true,
      })
    ).data,
  login: async (credentials: Credentials) =>
    (
      await api.post<AuthSession>('/api/v1/auth/login', credentials, {
        skipAuth: true,
      })
    ).data,
  logout: async (refreshToken: string) => {
    await api.post('/api/v1/auth/logout', { refreshToken }, { skipAuth: true });
  },
  /** A one-time code for a family member who forgot their password. */
  createResetCode: async (userId: string) =>
    (
      await api.post<{ code: string; expiresAt: string }>(
        '/api/v1/auth/password-reset-codes',
        { userId },
      )
    ).data,
  resetPassword: async (reset: {
    email: string;
    code: string;
    newPassword: string;
  }) =>
    (
      await api.post<AuthSession>('/api/v1/auth/reset-password', reset, {
        skipAuth: true,
      })
    ).data,
  changePassword: async (change: {
    currentPassword: string;
    newPassword: string;
  }) =>
    (await api.post<AuthSession>('/api/v1/auth/change-password', change)).data,
};

export const familyApi = {
  list: async () => (await api.get<Family[]>('/api/v1/families')).data,
  create: async (name: string) =>
    (await api.post<Family>('/api/v1/families', { name })).data,
  invite: async (familyId: string) =>
    (await api.post<FamilyInvitation>(`/api/v1/families/${familyId}/invite`))
      .data,
  join: async (token: string) =>
    (await api.post<Family>('/api/v1/families/join', { token })).data,
};

export const locationApi = {
  upload: async (location: LocationUpload) => {
    // No retry here: retries wait on a JS timer, which Android does not run
    // in the background. Failed readings are re-sent with the next one.
    await api.post('/api/v1/location/update', location);
  },
  latest: async (familyId: string) =>
    (
      await api.get<LatestLocation[]>('/api/v1/location/latest', {
        params: { familyId },
      })
    ).data,
  history: async (familyId: string, userId: string, from: Date, until: Date) =>
    (
      await api.get<LocationHistoryPoint[]>('/api/v1/location/history', {
        params: {
          familyId,
          userId,
          from: from.toISOString(),
          until: until.toISOString(),
        },
      })
    ).data,
  getSharing: async () =>
    (await api.get<LocationSharing>('/api/v1/location/sharing')).data,
  setSharing: async (paused: boolean) =>
    (await api.put<LocationSharing>('/api/v1/location/sharing', { paused }))
      .data,
};

export const placeApi = {
  list: async (familyId: string) =>
    (await api.get<Place[]>('/api/v1/places', { params: { familyId } })).data,
  create: async (familyId: string, place: PlaceInput) =>
    (await api.post<Place>('/api/v1/places', { familyId, ...place })).data,
  update: async (id: string, place: PlaceInput) =>
    (await api.put<Place>(`/api/v1/places/${id}`, place)).data,
  remove: async (id: string) => {
    await api.delete(`/api/v1/places/${id}`);
  },
};

export const notificationApi = {
  registerDevice: async (platform: 'Android' | 'iOS', token: string) =>
    (
      await api.post<DeviceRegistration>(
        '/api/v1/notifications/devices',
        { platform, token },
        { retryNonIdempotent: true },
      )
    ).data,
  removeDevice: async (id: string) => {
    await api.delete(`/api/v1/notifications/devices/${id}`);
  },
};
