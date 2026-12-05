import { createBottomTabNavigator } from '@react-navigation/bottom-tabs';
import { NavigationContainer } from '@react-navigation/native';
import {
  createNativeStackNavigator,
  type NativeStackScreenProps,
} from '@react-navigation/native-stack';
import React, { useEffect } from 'react';
import { StyleSheet, Text } from 'react-native';
import { useAuthStore } from '../auth/session';
import { ErrorView, LoadingView } from '../components/Screen';
import { colors } from '../components/theme';
import { useCurrentFamily } from '../family/queries';
import { getStrings, useStrings } from '../i18n';
import { useTrackingLifecycle } from '../location/useTrackingLifecycle';
import { enablePushNotifications } from '../notifications/push';
import { useLocationHub } from '../realtime/useLocationHub';
import { ForgotPasswordScreen } from '../screens/auth/ForgotPasswordScreen';
import { LoginScreen } from '../screens/auth/LoginScreen';
import { RegisterScreen } from '../screens/auth/RegisterScreen';
import { FamilySetupScreen } from '../screens/family/FamilySetupScreen';
import { MapScreen } from '../screens/map/MapScreen';
import { MemberDetailsScreen } from '../screens/map/MemberDetailsScreen';
import { PlaceEditorScreen } from '../screens/places/PlaceEditorScreen';
import { AddPlaceButton, PlacesScreen } from '../screens/places/PlacesScreen';
import { SettingsScreen } from '../screens/settings/SettingsScreen';
import { useSettingsStore } from '../settings/settingsStore';
import { describeError } from '../utils/errors';
import { flushPendingNavigation, navigationRef } from './navigationRef';
import type {
  AppTabParamList,
  AuthStackParamList,
  MapStackParamList,
  PlacesStackParamList,
} from './types';

const AuthStack = createNativeStackNavigator<AuthStackParamList>();
const MapStack = createNativeStackNavigator<MapStackParamList>();
const PlacesStack = createNativeStackNavigator<PlacesStackParamList>();
const Tabs = createBottomTabNavigator<AppTabParamList>();

function AuthNavigator() {
  const t = useStrings().nav;
  return (
    <AuthStack.Navigator>
      <AuthStack.Screen
        name="Login"
        component={LoginScreen}
        options={{ headerShown: false }}
      />
      <AuthStack.Screen
        name="Register"
        component={RegisterScreen}
        options={{ title: t.createAccount }}
      />
      <AuthStack.Screen
        name="ForgotPassword"
        component={ForgotPasswordScreen}
        options={{ title: t.forgotPassword }}
      />
    </AuthStack.Navigator>
  );
}

function MapNavigator() {
  const t = useStrings().nav;
  return (
    <MapStack.Navigator>
      <MapStack.Screen
        name="MapHome"
        component={MapScreen}
        options={{ title: t.familyMap }}
      />
      <MapStack.Screen name="MemberDetails" component={MemberDetailsScreen} />
    </MapStack.Navigator>
  );
}

// Module level, so the header button is not a component created during render.
// PlacesNavigator re-renders on a language change, which re-reads the title.
const placesListOptions = ({
  navigation,
}: NativeStackScreenProps<PlacesStackParamList, 'PlacesList'>) => ({
  title: getStrings().nav.places,
  headerRight: () => (
    <AddPlaceButton onPress={() => navigation.navigate('PlaceEditor', {})} />
  ),
});

function PlacesNavigator() {
  useStrings();
  return (
    <PlacesStack.Navigator>
      <PlacesStack.Screen
        name="PlacesList"
        component={PlacesScreen}
        options={placesListOptions}
      />
      <PlacesStack.Screen name="PlaceEditor" component={PlaceEditorScreen} />
    </PlacesStack.Navigator>
  );
}

const tabIcon =
  (glyph: string) =>
  ({ color }: { color: string }) =>
    <Text style={[styles.tabIcon, { color }]}>{glyph}</Text>;

const styles = StyleSheet.create({ tabIcon: { fontSize: 18 } });

/** The signed-in app: tabs plus the services that run while it is open. */
function AppTabs({ familyId }: { familyId: string }) {
  useLocationHub(familyId);
  useTrackingLifecycle();

  useEffect(() => {
    if (useSettingsStore.getState().notificationsEnabled) {
      enablePushNotifications().catch(() => undefined);
    }
    flushPendingNavigation();
  }, []);

  const t = useStrings().nav;
  return (
    <Tabs.Navigator screenOptions={{ tabBarActiveTintColor: colors.primary }}>
      <Tabs.Screen
        name="Map"
        component={MapNavigator}
        options={{
          title: t.map,
          headerShown: false,
          tabBarIcon: tabIcon('◉'),
        }}
      />
      <Tabs.Screen
        name="Places"
        component={PlacesNavigator}
        options={{
          title: t.places,
          headerShown: false,
          tabBarIcon: tabIcon('⌂'),
        }}
      />
      <Tabs.Screen
        name="Settings"
        component={SettingsScreen}
        options={{ title: t.settings, tabBarIcon: tabIcon('⚙') }}
      />
    </Tabs.Navigator>
  );
}

function SignedInNavigator() {
  const { family, isPending, isError, error, refetch } = useCurrentFamily();

  if (isPending) {
    return <LoadingView />;
  }
  if (isError) {
    return (
      <ErrorView
        message={describeError(error)}
        onRetry={() => void refetch()}
      />
    );
  }
  if (!family) {
    return <FamilySetupScreen />;
  }
  return <AppTabs familyId={family.id} />;
}

export function RootNavigator() {
  const status = useAuthStore(state => state.status);

  return (
    <NavigationContainer ref={navigationRef} onReady={flushPendingNavigation}>
      {status === 'restoring' ? (
        <LoadingView />
      ) : status === 'signedOut' ? (
        <AuthNavigator />
      ) : (
        <SignedInNavigator />
      )}
    </NavigationContainer>
  );
}
