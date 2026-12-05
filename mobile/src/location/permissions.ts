import { Alert, PermissionsAndroid, Platform } from 'react-native';

const { PERMISSIONS, RESULTS } = PermissionsAndroid;
let askedForBackground = false;

function confirm(title: string, message: string): Promise<boolean> {
  return new Promise(resolve =>
    Alert.alert(
      title,
      message,
      [
        { text: 'Not now', style: 'cancel', onPress: () => resolve(false) },
        { text: 'Continue', onPress: () => resolve(true) },
      ],
      { cancelable: false },
    ),
  );
}

/**
 * Android: asks for location access, then once per app run for "Allow all the
 * time", which tracking needs to restart after a reboot. Returns whether
 * tracking can start. iOS asks from the native module when tracking starts.
 */
export async function ensureLocationPermissions(): Promise<boolean> {
  if (Platform.OS !== 'android') {
    return true;
  }

  const result = await PermissionsAndroid.requestMultiple([
    PERMISSIONS.ACCESS_FINE_LOCATION,
    PERMISSIONS.ACCESS_COARSE_LOCATION,
  ]);
  const granted =
    result[PERMISSIONS.ACCESS_FINE_LOCATION] === RESULTS.GRANTED ||
    result[PERMISSIONS.ACCESS_COARSE_LOCATION] === RESULTS.GRANTED;
  if (!granted) {
    return false;
  }

  // Android 10+ grants background access separately (from Settings on 11+).
  if (
    Platform.Version >= 29 &&
    !askedForBackground &&
    !(await PermissionsAndroid.check(PERMISSIONS.ACCESS_BACKGROUND_LOCATION))
  ) {
    askedForBackground = true;
    const proceed = await confirm(
      'Allow FamilyNest to access your location all the time?',
      'FamilyNest shares your location with your family even when the app is closed, so they can see where you are and get place alerts. On the next screen, choose "Allow all the time".',
    );
    if (proceed) {
      await PermissionsAndroid.request(PERMISSIONS.ACCESS_BACKGROUND_LOCATION);
    }
  }
  return true;
}
