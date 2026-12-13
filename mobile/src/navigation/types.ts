import type { NavigatorScreenParams } from '@react-navigation/native';

export type AuthStackParamList = {
  Login: undefined;
  Register: undefined;
  /** email: pre-filled from the sign-in form. */
  ForgotPassword: { email?: string } | undefined;
};

export type MapStackParamList = {
  MapHome: undefined;
  MemberDetails: { userId: string };
};

export type PlacesStackParamList = {
  PlacesList: undefined;
  PlaceEditor: { placeId?: string };
};

export type AppTabParamList = {
  Map: NavigatorScreenParams<MapStackParamList>;
  Places: NavigatorScreenParams<PlacesStackParamList>;
  Settings: undefined;
};
