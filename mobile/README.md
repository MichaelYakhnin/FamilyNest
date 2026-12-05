# FamilyNest mobile app

React Native (TypeScript) client for the FamilyNest API. See
`../FamilyNest Agent Implementation Spec.md` (TASK-101 to TASK-112).

## Development

```bash
npm install
npm start            # Metro bundler
npm run android      # or: cd ios && pod install && cd .. && npm run ios
npm test             # Jest unit and component tests
npx tsc --noEmit     # type check
npm run lint
```

The app asks for the server URL on the sign-in screen. Defaults: Android
emulator `http://10.0.2.2:3000`, iOS simulator `http://localhost:3000`
(the Docker Compose stack's Nginx port).

## Maps

Maps use MapLibre with OpenStreetMap-based vector tiles from OpenFreeMap
(`src/map/mapStyle.ts`). No API key or account is needed. To use another
provider or self-hosted tiles, change `MAP_STYLE_URL` to any MapLibre style.

## Background location

Tracking uses our own native module, `modules/react-native-familynest-location`
(free, no license key):

- Android: a foreground service (persistent "Sharing your location"
  notification) gets a fused location about every minute. Each location runs
  the JS headless task `FamilyNestLocation`, also after the app was swiped
  away. Tracking restarts after a reboot or app update if it was on.
- iOS: Core Location in the `location` background mode. Significant-change
  monitoring relaunches the app after it was terminated.

`src/location/tracking.ts` uploads a location when the device moved more than
50 m or 5 minutes passed (`src/location/uploadPolicy.ts`). Android asks for
"Allow all the time" from `src/location/permissions.ts`; iOS asks when
tracking starts. The iOS code has not been built yet (no Mac available).

## Push notifications

Uses `react-native-push-notification` (Android: FCM, iOS: APNs device token),
matching the API's FCM/APNs providers.

- Android: put your Firebase project's `google-services.json` in
  `android/app/`. Without it the app builds, but push is disabled.
- iOS: enable the Push Notifications capability for your bundle id. The
  entitlement uses `aps-environment = development`; use `production` for
  App Store/TestFlight builds (and `APNS_USE_SANDBOX=false` on the server).

Never commit `google-services.json` or `GoogleService-Info.plist`; they are listed in `.gitignore`.
