import {
  batteryPercent,
  distanceMeters,
  shouldUpload,
  HEARTBEAT_TOLERANCE_MS,
  UPLOAD_INTERVAL_MS,
} from '../src/location/uploadPolicy';

const base = {
  latitude: 32.0853,
  longitude: 34.7818,
  timestamp: Date.UTC(2026, 11, 5, 12),
};
// ~0.0001 degrees of latitude is about 11.1 m.
const north = (meters: number, ms = 0) => ({
  latitude: base.latitude + meters / 111_195,
  longitude: base.longitude,
  timestamp: base.timestamp + ms,
});

describe('distanceMeters', () => {
  it('is zero for the same point and symmetric', () => {
    expect(distanceMeters(base, base)).toBe(0);
    expect(distanceMeters(base, north(100))).toBeCloseTo(
      distanceMeters(north(100), base),
      6,
    );
  });

  it('matches a known distance', () => {
    expect(distanceMeters(base, north(1000))).toBeCloseTo(1000, 0);
  });
});

describe('shouldUpload', () => {
  it('uploads the first reading', () => {
    expect(shouldUpload(null, base)).toBe(true);
  });

  it('uploads after moving more than 50 m', () => {
    expect(shouldUpload(base, north(51, 1_000))).toBe(true);
  });

  it('skips small moves within 5 minutes', () => {
    expect(shouldUpload(base, north(50, 1_000))).toBe(false);
    expect(
      shouldUpload(
        base,
        north(10, UPLOAD_INTERVAL_MS - HEARTBEAT_TOLERANCE_MS - 1),
      ),
    ).toBe(false);
  });

  it('uploads once 5 minutes have elapsed, even without moving', () => {
    expect(shouldUpload(base, north(0, UPLOAD_INTERVAL_MS))).toBe(true);
  });

  it('allows a few seconds of timer jitter on the 5 minutes', () => {
    expect(
      shouldUpload(base, north(0, UPLOAD_INTERVAL_MS - HEARTBEAT_TOLERANCE_MS)),
    ).toBe(true);
  });
});

describe('batteryPercent', () => {
  it('converts 0..1 to a clamped percentage', () => {
    expect(batteryPercent(0.834)).toBe(83);
    expect(batteryPercent(1)).toBe(100);
    expect(batteryPercent(0)).toBe(0);
    expect(batteryPercent(1.2)).toBe(100);
  });

  it('treats unknown levels as null', () => {
    expect(batteryPercent(-1)).toBeNull();
    expect(batteryPercent(Number.NaN)).toBeNull();
  });
});
