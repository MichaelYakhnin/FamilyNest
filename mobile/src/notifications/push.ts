import PushNotificationIOS from '@react-native-community/push-notification-ios';
import { PermissionsAndroid, Platform } from 'react-native';
import PushNotification, { Importance } from 'react-native-push-notification';
import { notificationApi } from '../api/endpoints';
import { useAuthStore } from '../auth/session';
import { openMemberDetails } from '../navigation/navigationRef';
import { useSettingsStore } from '../settings/settingsStore';
import { isHttpStatus } from '../utils/errors';
import { getStrings } from '../i18n';

const CHANNEL_ID = 'familynest-alerts';

/** The APNs (iOS) or FCM (Android) token reported by the OS. */
let deviceToken: string | null = null;
let configured = false;

type ReceivedNotification = Parameters<
  NonNullable<
    Parameters<typeof PushNotification.configure>[0]['onNotification']
  >
>[0];

/**
 * Handles a push in all app states:
 * - Foreground: Android shows it as a local notification (iOS shows the
 *   banner natively, see AppDelegate.willPresent).
 * - Background / terminated: the OS shows it; tapping it delivers it here
 *   with userInteraction set (popInitialNotification covers a cold start),
 *   and the app opens the member it concerns.
 */
export function handleNotification(notification: ReceivedNotification): void {
  const data = (notification.data ?? {}) as Record<string, string | undefined>;

  if (notification.userInteraction) {
    if (data.userId) {
      openMemberDetails(data.userId);
    }
  } else if (
    notification.foreground &&
    Platform.OS === 'android' &&
    data.type
  ) {
    const title = (notification as { title?: string }).title;
    const message =
      typeof notification.message === 'string'
        ? notification.message
        : getStrings().notifications.fallbackMessage;
    PushNotification.localNotification({
      channelId: CHANNEL_ID,
      title: title ?? 'FamilyNest',
      message,
      // Re-delivered to this handler with userInteraction when tapped.
      userInfo: data,
    });
  }

  if (Platform.OS === 'ios') {
    notification.finish(PushNotificationIOS.FetchResult.NoData);
  }
}

/**
 * Must run at startup outside React (index.js) so notifications that launch
 * or wake the app are handled.
 */
export function configurePushNotifications(): void {
  if (configured) {
    return;
  }
  configured = true;

  PushNotification.createChannel(
    {
      channelId: CHANNEL_ID,
      // Named in the device language at first start; Android keeps that name.
      channelName: getStrings().notifications.channelName,
      channelDescription: getStrings().notifications.channelDescription,
      importance: Importance.HIGH,
      vibrate: true,
    },
    () => undefined,
  );

  PushNotification.configure({
    onRegister: ({ token }) => {
      deviceToken = token;
      void syncDeviceRegistration();
    },
    onNotification: handleNotification,
    onRegistrationError: () => undefined,
    permissions: { alert: true, badge: true, sound: true },
    popInitialNotification: true,
    // On Android this only fetches the FCM token (no prompt). The iOS prompt,
    // and Android 13+ runtime permission, wait for enablePushNotifications().
    requestPermissions: Platform.OS === 'android',
  });
}

async function requestPermission(): Promise<boolean> {
  if (Platform.OS === 'android') {
    if (Platform.Version < 33) {
      return true;
    }
    const result = await PermissionsAndroid.request(
      PermissionsAndroid.PERMISSIONS.POST_NOTIFICATIONS,
    );
    return result === PermissionsAndroid.RESULTS.GRANTED;
  }

  // Also registers with APNs; the token arrives through onRegister.
  const permissions = await PushNotification.requestPermissions();
  return !!permissions.alert;
}

/**
 * Brings the server's device registration in line with the user's choice:
 * registers the current token when notifications are on, removes it when off.
 */
export async function syncDeviceRegistration(): Promise<void> {
  if (useAuthStore.getState().status !== 'signedIn') {
    return;
  }

  const settings = useSettingsStore.getState();
  if (settings.notificationsEnabled && deviceToken) {
    const registration = await notificationApi.registerDevice(
      Platform.OS === 'ios' ? 'iOS' : 'Android',
      deviceToken,
    );
    settings.setDeviceRegistrationId(registration.id);
  } else if (!settings.notificationsEnabled && settings.deviceRegistrationId) {
    await unregisterDevice();
  }
}

/** Call after sign-in: asks for permission if needed and registers the device. */
export async function enablePushNotifications(): Promise<boolean> {
  const granted = await requestPermission();
  if (!granted) {
    return false;
  }

  useSettingsStore.getState().setNotificationsEnabled(true);
  await syncDeviceRegistration();
  return true;
}

export async function disablePushNotifications(): Promise<void> {
  useSettingsStore.getState().setNotificationsEnabled(false);
  await unregisterDevice();
}

/** Removes this device's registration from the server (e.g. on sign-out). */
export async function unregisterDevice(): Promise<void> {
  const settings = useSettingsStore.getState();
  if (!settings.deviceRegistrationId) {
    return;
  }
  try {
    await notificationApi.removeDevice(settings.deviceRegistrationId);
  } catch (error) {
    // 404: already removed (for example as an invalid token).
    if (!isHttpStatus(error, 404)) {
      throw error;
    }
  }
  settings.setDeviceRegistrationId(null);
}
