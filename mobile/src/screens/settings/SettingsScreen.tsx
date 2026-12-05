import { useMutation } from '@tanstack/react-query';
import React, { useState } from 'react';
import { Alert, Share, StyleSheet, Switch, Text, View } from 'react-native';
import { familyApi, locationApi } from '../../api/endpoints';
import type { LocationSharing } from '../../api/types';
import { signOut } from '../../auth/signOut';
import { Button } from '../../components/Button';
import { ErrorText, FormScreen } from '../../components/Screen';
import { ServerUrlField } from '../../components/ServerUrlField';
import { colors, spacing } from '../../components/theme';
import { useCurrentFamily, useLocationSharing } from '../../family/queries';
import {
  disablePushNotifications,
  enablePushNotifications,
} from '../../notifications/push';
import { queryClient, queryKeys } from '../../queryClient';
import { useSettingsStore } from '../../settings/settingsStore';
import { describeError } from '../../utils/errors';

const confirm = (title: string, message: string, action: string) =>
  new Promise<boolean>(resolve =>
    Alert.alert(title, message, [
      { text: 'Cancel', style: 'cancel', onPress: () => resolve(false) },
      { text: action, style: 'destructive', onPress: () => resolve(true) },
    ]),
  );

function SettingRow({
  label,
  description,
  value,
  onValueChange,
  disabled,
}: {
  label: string;
  description: string;
  value: boolean;
  onValueChange: (value: boolean) => void;
  disabled?: boolean;
}) {
  return (
    <View style={styles.row}>
      <View style={styles.rowText}>
        <Text style={styles.rowLabel}>{label}</Text>
        <Text style={styles.rowDescription}>{description}</Text>
      </View>
      <Switch
        accessibilityLabel={label}
        value={value}
        onValueChange={onValueChange}
        disabled={disabled}
        trackColor={{ true: colors.primary }}
      />
    </View>
  );
}

export function SettingsScreen() {
  const { family } = useCurrentFamily();
  const sharing = useLocationSharing();
  const notificationsEnabled = useSettingsStore(
    state => state.notificationsEnabled,
  );
  const [error, setError] = useState<string | null>(null);

  const setSharing = useMutation({
    mutationFn: (share: boolean) => locationApi.setSharing(!share),
    // Background tracking follows this cache entry (see useTrackingLifecycle).
    onSuccess: result =>
      queryClient.setQueryData<LocationSharing>(queryKeys.sharing, result),
    onError: err => setError(describeError(err)),
  });

  const setNotifications = useMutation({
    mutationFn: async (enabled: boolean) => {
      if (!enabled) {
        await disablePushNotifications();
      } else if (!(await enablePushNotifications())) {
        throw new Error(
          'Allow notifications for FamilyNest in your device settings.',
        );
      }
    },
    onError: err => setError(describeError(err)),
  });

  const invite = useMutation({
    mutationFn: () => familyApi.invite(family!.id),
    onSuccess: invitation =>
      void Share.share({
        message:
          `Join "${family?.name}" on FamilyNest with this invitation code ` +
          `(valid for 72 hours):\n\n${invitation.token}`,
      }),
    onError: err => setError(describeError(err)),
  });

  const confirmServerChange = (url: string) =>
    confirm(
      'Change server?',
      `You will be signed out and connect to ${url}.`,
      'Change',
    ).then(async confirmed => {
      if (confirmed) {
        await signOut();
      }
      return confirmed;
    });

  const confirmSignOut = async () => {
    if (
      await confirm(
        'Sign out?',
        'Location sharing stops on this device.',
        'Sign out',
      )
    ) {
      await signOut();
    }
  };

  const shareLocation = setSharing.isPending
    ? setSharing.variables
    : sharing.data
    ? !sharing.data.paused
    : false;

  return (
    <FormScreen>
      <Text style={styles.section}>Location</Text>
      <SettingRow
        label="Share my location"
        description={
          shareLocation
            ? `${family?.name ?? 'Your family'} can see where you are.`
            : 'Your family sees that you paused sharing.'
        }
        value={shareLocation}
        onValueChange={value => {
          setError(null);
          setSharing.mutate(value);
        }}
        disabled={!sharing.data || setSharing.isPending}
      />

      <Text style={styles.section}>Notifications</Text>
      <SettingRow
        label="Family alerts"
        description="Place arrivals and departures, low battery and SOS alerts."
        value={
          setNotifications.isPending
            ? !!setNotifications.variables
            : notificationsEnabled
        }
        onValueChange={value => {
          setError(null);
          setNotifications.mutate(value);
        }}
        disabled={setNotifications.isPending}
      />

      <Text style={styles.section}>Family</Text>
      <Text style={styles.familyName}>{family?.name}</Text>
      <Button
        title="Invite a family member"
        variant="secondary"
        onPress={() => invite.mutate()}
        loading={invite.isPending}
        disabled={!family}
      />

      <Text style={styles.section}>Server</Text>
      <ServerUrlField confirmChange={confirmServerChange} />

      <ErrorText message={error} />
      <View style={styles.signOut}>
        <Button
          title="Sign out"
          variant="danger"
          onPress={() => void confirmSignOut()}
        />
      </View>
    </FormScreen>
  );
}

const styles = StyleSheet.create({
  section: {
    fontSize: 13,
    fontWeight: '700',
    color: colors.muted,
    textTransform: 'uppercase',
    marginTop: spacing.lg,
    marginBottom: spacing.sm,
  },
  row: { flexDirection: 'row', alignItems: 'center', gap: spacing.md },
  rowText: { flex: 1 },
  rowLabel: { fontSize: 16, color: colors.text, fontWeight: '600' },
  rowDescription: { color: colors.muted, marginTop: 2 },
  familyName: { fontSize: 16, color: colors.text, marginBottom: spacing.sm },
  signOut: { marginTop: spacing.lg },
});
