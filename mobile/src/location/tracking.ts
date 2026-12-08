import {
  isLocationTrackingEnabled,
  type NativeLocation,
  registerLocationHandler,
  startLocationTracking,
  stopLocationTracking,
} from 'react-native-familynest-location';
import { locationApi } from '../api/endpoints';
import type { LocationSharing } from '../api/types';
import { restoreSession, useAuthStore } from '../auth/session';
import { queryClient, queryKeys } from '../queryClient';
import { waitForSettings } from '../settings/settingsStore';
import { getStrings } from '../i18n';
import { isHttpStatus } from '../utils/errors';
import { ensureLocationPermissions } from './permissions';
import {
  batteryPercent,
  shouldUpload,
  type TrackedPoint,
} from './uploadPolicy';

let lastUploaded: TrackedPoint | null = null;
let lastBatteryPercent = 100;
/** Uploads run one at a time, in order: Android delivers fixes in batches. */
let queue: Promise<void> = Promise.resolve();

/**
 * Starts native tracking: an Android foreground service (with a persistent
 * notification) or iOS Core Location in the "location" background mode. It
 * reports a location about every minute and whenever the device moves (on
 * Android, batched, and only fixes that could pass the upload rule); the
 * upload policy below decides what is sent.
 */
export async function startTracking(): Promise<void> {
  if (!(await ensureLocationPermissions())) {
    return;
  }
  if (!(await isLocationTrackingEnabled())) {
    lastUploaded = null;
  }
  const t = getStrings().notifications;
  await startLocationTracking({ title: t.trackingTitle, text: t.trackingText });
}

export async function stopTracking(): Promise<void> {
  await stopLocationTracking();
  lastUploaded = null;
}

async function handleLocation(location: NativeLocation): Promise<void> {
  const point: TrackedPoint = {
    latitude: location.latitude,
    longitude: location.longitude,
    timestamp: location.timestamp,
  };
  if (!shouldUpload(lastUploaded, point)) {
    return;
  }

  // Unknown battery levels (e.g. simulators) reuse the last known value.
  lastBatteryPercent = batteryPercent(location.battery) ?? lastBatteryPercent;
  try {
    await locationApi.upload({
      latitude: point.latitude,
      longitude: point.longitude,
      accuracy: location.accuracy,
      batteryLevel: lastBatteryPercent,
      recordedAt: new Date(point.timestamp).toISOString(),
    });
    lastUploaded = point;
  } catch (error) {
    if (isHttpStatus(error, 409)) {
      // Sharing was paused on another device or by the server: stop.
      queryClient.setQueryData<LocationSharing>(queryKeys.sharing, {
        paused: true,
        pausedAt: new Date().toISOString(),
      });
      await stopTracking();
    } else if (useAuthStore.getState().status === 'signedOut') {
      await stopTracking();
    }
    // Other failures are retried with the next location.
  }
}

/**
 * Receives every native location, also after the app was closed (Android
 * headless task, iOS background relaunch), so it restores the session first.
 */
export async function handleNativeLocation(
  location: NativeLocation,
): Promise<void> {
  await waitForSettings();
  if (useAuthStore.getState().status === 'restoring') {
    await restoreSession();
  }
  if (useAuthStore.getState().status !== 'signedIn') {
    await stopTracking();
    return;
  }
  const run = queue.then(() => handleLocation(location));
  queue = run.catch(() => undefined);
  await run;
}

/** Call once from index.js, outside React. */
export function registerTrackingHeadlessTask(): void {
  registerLocationHandler(handleNativeLocation);
}
