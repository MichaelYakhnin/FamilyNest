import { Platform } from 'react-native';
import BackgroundGeolocation, {
  type HeadlessEvent,
  type Location,
  type Subscription,
} from 'react-native-background-geolocation';
import { locationApi } from '../api/endpoints';
import type { LocationSharing } from '../api/types';
import { restoreSession, useAuthStore } from '../auth/session';
import { queryClient, queryKeys } from '../queryClient';
import { waitForSettings } from '../settings/settingsStore';
import { isHttpStatus } from '../utils/errors';
import {
  batteryPercent,
  shouldUpload,
  type TrackedPoint,
  UPLOAD_DISTANCE_METERS,
  UPLOAD_INTERVAL_MS,
} from './uploadPolicy';

let lastUploaded: TrackedPoint | null = null;
let lastBatteryPercent = 100;
let uploading = false;
let ready: Promise<void> | null = null;
let subscriptions: Subscription[] = [];

/**
 * Configures the native tracker once. Android runs a foreground service
 * (with a persistent notification); iOS uses the "location" background mode.
 */
function ensureReady(): Promise<void> {
  ready ??= (async () => {
    subscriptions.forEach(subscription => subscription.remove());
    subscriptions = [
      BackgroundGeolocation.onLocation(
        location => void handleLocation(location),
        () => undefined,
      ),
      BackgroundGeolocation.onHeartbeat(() => void handleHeartbeat()),
    ];

    await BackgroundGeolocation.ready({
      geolocation: {
        desiredAccuracy: BackgroundGeolocation.DesiredAccuracy.High,
        // The plugin reports movement every 50 m; the 5-minute rule is driven
        // by the heartbeat below.
        distanceFilter: UPLOAD_DISTANCE_METERS,
        disableElasticity: true,
        stopTimeout: 5,
        locationAuthorizationRequest: 'Always',
        showsBackgroundLocationIndicator: true,
      },
      app: {
        stopOnTerminate: false,
        startOnBoot: true,
        enableHeadless: true,
        heartbeatInterval: UPLOAD_INTERVAL_MS / 1000,
        // iOS only delivers heartbeats while stationary if suspension is
        // prevented; this costs battery but is needed for the 5-minute rule.
        preventSuspend: Platform.OS === 'ios',
        notification: {
          title: 'FamilyNest',
          text: 'Sharing your location with your family',
          channelName: 'Location sharing',
        },
        backgroundPermissionRationale: {
          title: 'Allow FamilyNest to access your location all the time?',
          message:
            'FamilyNest shares your location with your family even when the app is closed, so they can see where you are and get place alerts.',
          positiveAction: 'Change to "{backgroundPermissionOptionLabel}"',
          negativeAction: 'Cancel',
        },
      },
    });
  })().catch(error => {
    ready = null;
    throw error;
  });

  return ready;
}

export async function startTracking(): Promise<void> {
  await ensureReady();
  const state = await BackgroundGeolocation.getState();
  if (!state.enabled) {
    lastUploaded = null;
    await BackgroundGeolocation.start();
  }
}

export async function stopTracking(): Promise<void> {
  if (!ready) {
    const state = await BackgroundGeolocation.getState();
    if (!state.enabled) {
      return;
    }
  }
  await BackgroundGeolocation.stop();
  lastUploaded = null;
}

function toPoint(location: Location): TrackedPoint {
  return {
    latitude: location.coords.latitude,
    longitude: location.coords.longitude,
    timestamp: new Date(location.timestamp).getTime(),
  };
}

async function handleLocation(location: Location): Promise<void> {
  const point = toPoint(location);
  if (uploading || !shouldUpload(lastUploaded, point)) {
    return;
  }

  // Unknown battery levels (e.g. simulators) reuse the last known value.
  lastBatteryPercent =
    batteryPercent(location.battery.level) ?? lastBatteryPercent;
  uploading = true;
  try {
    await locationApi.upload({
      latitude: point.latitude,
      longitude: point.longitude,
      accuracy: location.coords.accuracy,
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
    // Other failures are retried with the next location or heartbeat.
  } finally {
    uploading = false;
  }
}

/** Every 5 minutes: take a fresh fix so a stationary member still reports. */
async function handleHeartbeat(): Promise<void> {
  try {
    const location = await BackgroundGeolocation.getCurrentPosition({
      samples: 1,
      persist: false,
      timeout: 30,
      maximumAge: 10_000,
    });
    await handleLocation(location);
  } catch {
    // No fix available right now; the next heartbeat tries again.
  }
}

/**
 * Android headless task: runs location events after the app was terminated
 * (stopOnTerminate: false). Register it in index.js.
 */
export async function backgroundGeolocationHeadlessTask(
  event: HeadlessEvent,
): Promise<void> {
  await waitForSettings();
  if (useAuthStore.getState().status === 'restoring') {
    await restoreSession();
  }
  if (useAuthStore.getState().status !== 'signedIn') {
    await BackgroundGeolocation.stop();
    return;
  }

  if (event.name === 'location') {
    await handleLocation(event.params as Location);
  } else if (event.name === 'heartbeat') {
    await handleHeartbeat();
  }
}

export function registerTrackingHeadlessTask(): void {
  BackgroundGeolocation.registerHeadlessTask(backgroundGeolocationHeadlessTask);
}
