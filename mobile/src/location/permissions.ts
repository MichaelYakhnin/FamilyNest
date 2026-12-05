import { Alert, PermissionsAndroid, Platform } from 'react-native';
import { getStrings } from '../i18n';

const { PERMISSIONS, RESULTS } = PermissionsAndroid;
let askedForBackground = false;

function confirm(title: string, message: string): Promise<boolean> {
  const t = getStrings().permissions;
  return new Promise(resolve =>
    Alert.alert(
      title,
      message,
      [
        { text: t.notNow, style: 'cancel', onPress: () => resolve(false) },
        { text: t.continue, onPress: () => resolve(true) },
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
    const t = getStrings().permissions;
    const proceed = await confirm(t.backgroundTitle, t.backgroundMessage);
    if (proceed) {
      await PermissionsAndroid.request(PERMISSIONS.ACCESS_BACKGROUND_LOCATION);
    }
  }
  return true;
}
