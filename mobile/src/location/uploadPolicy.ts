/** Upload when the device moved more than this many meters... */
export const UPLOAD_DISTANCE_METERS = 50;
/** ...or when this much time passed since the last upload. */
export const UPLOAD_INTERVAL_MS = 5 * 60 * 1000;
/**
 * Fixes arrive on a timer with some jitter; a fix a few seconds short of the
 * 5 minutes still counts, or the heartbeat would slip to the next fix.
 * The Android service uses the same slack.
 */
export const HEARTBEAT_TOLERANCE_MS = 15 * 1000;

export interface TrackedPoint {
  latitude: number;
  longitude: number;
  /** Milliseconds since the epoch. */
  timestamp: number;
}

const EARTH_RADIUS_METERS = 6_371_000;
const toRadians = (degrees: number) => (degrees * Math.PI) / 180;

/** Great-circle distance in meters (haversine formula). */
type LatLng = Pick<TrackedPoint, 'latitude' | 'longitude'>;

export function distanceMeters(a: LatLng, b: LatLng): number {
  const dLat = toRadians(b.latitude - a.latitude);
  const dLon = toRadians(b.longitude - a.longitude);
  const h =
    Math.sin(dLat / 2) ** 2 +
    Math.cos(toRadians(a.latitude)) *
      Math.cos(toRadians(b.latitude)) *
      Math.sin(dLon / 2) ** 2;
  return 2 * EARTH_RADIUS_METERS * Math.asin(Math.min(1, Math.sqrt(h)));
}

/** Upload rule: distance > 50 m OR 5 minutes elapsed since the last upload. */
export function shouldUpload(
  lastUploaded: TrackedPoint | null,
  next: TrackedPoint,
): boolean {
  if (!lastUploaded) {
    return true;
  }

  return (
    distanceMeters(lastUploaded, next) > UPLOAD_DISTANCE_METERS ||
    next.timestamp - lastUploaded.timestamp >=
      UPLOAD_INTERVAL_MS - HEARTBEAT_TOLERANCE_MS
  );
}

/** Converts a 0..1 battery reading to a percentage; unknown (-1) becomes null. */
export function batteryPercent(level: number): number | null {
  if (!Number.isFinite(level) || level < 0) {
    return null;
  }
  return Math.max(0, Math.min(100, Math.round(level * 100)));
}
