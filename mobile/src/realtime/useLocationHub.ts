import {
  HubConnection,
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
} from '@microsoft/signalr';
import { useEffect } from 'react';
import { Alert, AppState } from 'react-native';
import type { Family, LatestLocation } from '../api/types';
import { getValidAccessToken } from '../auth/session';
import { queryClient, queryKeys } from '../queryClient';
import { getServerUrl } from '../settings/settingsStore';
import { getStrings } from '../i18n';
import { memberName } from '../utils/format';
import {
  applyLocationUpdate,
  type FamilyMemberEvent,
  type LocationUpdatedEvent,
  removeMemberLocation,
  setMemberPaused,
} from './cacheUpdates';

const RESTART_DELAYS_MS = [2_000, 5_000, 10_000, 30_000];

function findMemberName(familyId: string, userId: string): string {
  const families = queryClient.getQueryData<Family[]>(queryKeys.families);
  const member = families
    ?.find(family => family.id === familyId)
    ?.members.find(item => item.userId === userId);
  return memberName(member);
}

function registerHandlers(connection: HubConnection, familyId: string): void {
  connection.on('LocationUpdated', (event: LocationUpdatedEvent) => {
    if (event.familyId !== familyId) {
      return;
    }
    queryClient.setQueryData<LatestLocation[]>(
      queryKeys.latest(familyId),
      current => applyLocationUpdate(current, event),
    );
    // Refetches the member's timeline only while it is on screen.
    void queryClient.invalidateQueries({
      queryKey: queryKeys.history(familyId, event.userId),
    });
    // A location from a paused member means they resumed sharing.
    queryClient.setQueryData<Family[]>(queryKeys.families, families =>
      setMemberPaused(families, familyId, event.userId, false),
    );
  });

  connection.on('SharingPaused', (event: FamilyMemberEvent) => {
    if (event.familyId !== familyId) {
      return;
    }
    queryClient.setQueryData<LatestLocation[]>(
      queryKeys.latest(familyId),
      current => removeMemberLocation(current, event.userId),
    );
    queryClient.setQueryData<Family[]>(queryKeys.families, families =>
      setMemberPaused(families, familyId, event.userId, true),
    );
  });

  connection.on('MemberJoined', (event: FamilyMemberEvent) => {
    if (event.familyId === familyId) {
      void queryClient.invalidateQueries({ queryKey: queryKeys.families });
    }
  });

  connection.on('SOSActivated', (event: FamilyMemberEvent) => {
    if (event.familyId === familyId) {
      const t = getStrings().alerts;
      Alert.alert(
        t.sosTitle,
        t.sosMessage(findMemberName(familyId, event.userId)),
      );
    }
  });
}

/**
 * Keeps a SignalR connection to /hubs/location subscribed to the family while
 * mounted. Reconnects automatically, re-joins the family group, and reloads
 * latest locations after a reconnect, since realtime delivery is best effort.
 */
export function useLocationHub(familyId: string | undefined): void {
  useEffect(() => {
    if (!familyId) {
      return;
    }

    let disposed = false;
    let restartTimer: ReturnType<typeof setTimeout> | undefined;
    let restartAttempt = 0;

    const connection = new HubConnectionBuilder()
      .withUrl(`${getServerUrl()}/hubs/location`, {
        accessTokenFactory: async () => (await getValidAccessToken()) ?? '',
      })
      .withAutomaticReconnect()
      .configureLogging(LogLevel.None)
      .build();

    registerHandlers(connection, familyId);

    const resync = () =>
      queryClient.invalidateQueries({ queryKey: queryKeys.latest(familyId) });

    const start = async () => {
      if (disposed || connection.state !== HubConnectionState.Disconnected) {
        return;
      }
      try {
        await connection.start();
        await connection.invoke('JoinFamily', familyId);
        restartAttempt = 0;
        await resync();
      } catch {
        scheduleRestart();
      }
    };

    const scheduleRestart = () => {
      if (disposed) {
        return;
      }
      clearTimeout(restartTimer);
      const delay =
        RESTART_DELAYS_MS[
          Math.min(restartAttempt, RESTART_DELAYS_MS.length - 1)
        ];
      restartAttempt += 1;
      restartTimer = setTimeout(() => void start(), delay);
    };

    connection.onreconnected(async () => {
      try {
        await connection.invoke('JoinFamily', familyId);
        await resync();
      } catch {
        await connection.stop();
      }
    });
    // Closed after automatic reconnect gave up, or when the server closed the
    // connection because the access token expired: start again.
    connection.onclose(() => scheduleRestart());

    const appState = AppState.addEventListener('change', state => {
      if (state === 'active') {
        void start();
        void resync();
      }
    });

    void start();

    return () => {
      disposed = true;
      clearTimeout(restartTimer);
      appState.remove();
      void connection.stop();
    };
  }, [familyId]);
}
