import { createNavigationContainerRef } from '@react-navigation/native';
import type { AppTabParamList } from './types';

export const navigationRef = createNavigationContainerRef<AppTabParamList>();

let pendingMemberId: string | null = null;

/**
 * Opens a member's details, e.g. from a tapped notification. When the app is
 * still starting (terminated state), the navigation runs once the signed-in
 * screens are ready.
 */
export function openMemberDetails(userId: string): void {
  if (
    navigationRef.isReady() &&
    navigationRef.getRootState()?.routeNames.includes('Map')
  ) {
    navigationRef.navigate('Map', {
      screen: 'MemberDetails',
      params: { userId },
    });
    pendingMemberId = null;
  } else {
    pendingMemberId = userId;
  }
}

/** Runs navigation requested before the app tabs were mounted. */
export function flushPendingNavigation(): void {
  if (pendingMemberId) {
    openMemberDetails(pendingMemberId);
  }
}
