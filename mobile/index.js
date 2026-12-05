/**
 * @format
 */

import { AppRegistry } from 'react-native';
import App from './App';
import { name as appName } from './app.json';
import { registerTrackingHeadlessTask } from './src/location/tracking';
import { configurePushNotifications } from './src/notifications/push';

// Both must be set up outside React so they work when the OS starts the app
// in the background (headless location events, tapped notifications).
configurePushNotifications();
registerTrackingHeadlessTask();

AppRegistry.registerComponent(appName, () => App);
