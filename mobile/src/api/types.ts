// DTOs returned by the FamilyNest API (camelCase JSON).

export interface AuthSession {
  accessToken: string;
  refreshToken: string;
  accessTokenExpiresAt: string;
  refreshTokenExpiresAt: string;
  emailVerified: boolean;
}

export interface FamilyMember {
  userId: string;
  email: string | null;
  joinedAt: string;
  isSharingPaused: boolean;
}

export interface Family {
  id: string;
  name: string;
  createdAt: string;
  members: FamilyMember[];
}

export interface FamilyInvitation {
  familyId: string;
  token: string;
  expiresAt: string;
}

export interface LatestLocation {
  userId: string;
  latitude: number;
  longitude: number;
  accuracy: number;
  batteryLevel: number;
  recordedAt: string;
}

export type LocationHistoryPoint = LatestLocation;

export interface LocationUpload {
  latitude: number;
  longitude: number;
  accuracy: number;
  batteryLevel: number;
  recordedAt: string;
}

export interface LocationSharing {
  paused: boolean;
  pausedAt: string | null;
}

export interface Place {
  id: string;
  familyId: string;
  name: string;
  latitude: number;
  longitude: number;
  radiusMeters: number;
  createdAt: string;
  updatedAt: string;
}

export interface PlaceInput {
  name: string;
  latitude: number;
  longitude: number;
  radiusMeters: number;
}

export interface DeviceRegistration {
  id: string;
  platform: 'Android' | 'iOS';
  updatedAt: string;
}

/** RFC 7807 problem details, as returned for API errors. */
export interface ProblemDetails {
  title?: string;
  detail?: string;
  status?: number;
  errors?: Record<string, string[]>;
}
