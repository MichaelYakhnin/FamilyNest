import { AppRegistry, Platform } from 'react-native';
import NativeFamilyNestLocation, {
  type NativeLocation,
} from './NativeFamilyNestLocation';

export type { NativeLocation };

/** Name of the Android headless task that receives every location. */
export const HEADLESS_TASK_NAME = 'FamilyNestLocation';

function nativeModule() {
  if (!NativeFamilyNestLocation) {
    throw new Error('FamilyNestLocation native module is not linked.');
  }
  return NativeFamilyNestLocation;
}

export const startLocationTracking = (notification: {
  title: string;
  text: string;
}) => nativeModule().start(notification.title, notification.text);
export const stopLocationTracking = () => nativeModule().stop();
export const isLocationTrackingEnabled = () => nativeModule().isEnabled();

/**
 * Registers the location handler. Call once at startup, outside React:
 * Android runs it as a headless JS task (also after the app was closed);
 * iOS calls it from the module's event emitter.
 */
export function registerLocationHandler(
  handler: (location: NativeLocation) => Promise<void>,
): void {
  if (Platform.OS === 'android') {
    AppRegistry.registerHeadlessTask(HEADLESS_TASK_NAME, () => handler);
  } else {
    NativeFamilyNestLocation?.onLocation(location => void handler(location));
  }
}
