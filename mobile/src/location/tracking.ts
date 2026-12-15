import {
  isLocationTrackingEnabled,
  type NativeLocation,
  registerLocationHandler,
  startLocationTracking,
  stopLocationTracking,
} from 'react-native-familynest-location';
import { locationApi } from '../api/endpoints';
import type { LocationSharing, LocationUpload } from '../api/types';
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

/** The last reading accepted for upload (sent, or waiting in `pending`). */
let lastAccepted: TrackedPoint | null = null;
let lastBatteryPercent = 100;
/**
 * Readings not yet on the server, oldest first. A failed upload stays here
 * and is sent again with the next reading: no retry waits on a JS timer,
 * because Android does not run JS timers while the app is in the background,
 * and such a wait once held every later reading until the app was opened.
 */
let pending: LocationUpload[] = [];
/** Keeps at most this many unsent readings (several hours offline). */
const MAX_PENDING = 500;
/** Uploads run one at a time, in order: Android delivers fixes in batches. */
let queue: Promise<void> = Promise.resolve();
/** When the running upload started, or null when none is running. */
let runningSince: number | null = null;
/**
 * A run that takes longer than this is stuck (each request times out
 * natively after 15 s): the next reading starts a new run instead of
 * waiting behind it. Checked by clock, not by timer.
 */
const STUCK_AFTER_MS = 2 * 60 * 1000;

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
    lastAccepted = null;
  }
  const t = getStrings().notifications;
  await startLocationTracking({ title: t.trackingTitle, text: t.trackingText });
}

export async function stopTracking(): Promise<void> {
  await stopLocationTracking();
  lastAccepted = null;
  pending = [];
}

function acceptLocation(location: NativeLocation): void {
  const point: TrackedPoint = {
    latitude: location.latitude,
    longitude: location.longitude,
    timestamp: location.timestamp,
  };
  if (!shouldUpload(lastAccepted, point)) {
    return;
  }
  lastAccepted = point;

  // Unknown battery levels (e.g. simulators) reuse the last known value.
  lastBatteryPercent = batteryPercent(location.battery) ?? lastBatteryPercent;
  pending.push({
    latitude: point.latitude,
    longitude: point.longitude,
    accuracy: location.accuracy,
    batteryLevel: lastBatteryPercent,
    recordedAt: new Date(point.timestamp).toISOString(),
  });
  if (pending.length > MAX_PENDING) {
    pending = pending.slice(-MAX_PENDING);
  }
}

/** Sends waiting readings, oldest first, until one fails. */
async function sendPending(): Promise<void> {
  while (pending.length > 0) {
    const next = pending[0];
    try {
      await locationApi.upload(next);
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
      } else if (isHttpStatus(error, 400)) {
        // The server will never take this reading: skip it.
        pending = pending.filter(item => item !== next);
        continue;
      }
      // Other failures (offline, timeouts): kept for the next reading.
      return;
    }
    pending = pending.filter(item => item !== next);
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
  acceptLocation(location);

  const stuck =
    runningSince !== null && Date.now() - runningSince > STUCK_AFTER_MS;
  const run = (stuck ? Promise.resolve() : queue).then(async () => {
    runningSince = Date.now();
    try {
      await sendPending();
    } finally {
      runningSince = null;
    }
  });
  queue = run.catch(() => undefined);
  await run;
}

/** Call once from index.js, outside React. */
export function registerTrackingHeadlessTask(): void {
  registerLocationHandler(handleNativeLocation);
}
