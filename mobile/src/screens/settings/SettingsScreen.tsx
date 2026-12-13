import { useMutation } from '@tanstack/react-query';
import React, { useState } from 'react';
import {
  Alert,
  Pressable,
  Share,
  StyleSheet,
  Switch,
  Text,
  View,
} from 'react-native';
import { familyApi, locationApi } from '../../api/endpoints';
import type { LocationSharing } from '../../api/types';
import { signOut } from '../../auth/signOut';
import { Button } from '../../components/Button';
import { ErrorText, FormScreen } from '../../components/Screen';
import { ServerUrlField } from '../../components/ServerUrlField';
import { colors, spacing } from '../../components/theme';
import { useCurrentFamily, useLocationSharing } from '../../family/queries';
import { getStrings, LANGUAGES, useStrings } from '../../i18n';
import {
  disablePushNotifications,
  enablePushNotifications,
} from '../../notifications/push';
import { queryClient, queryKeys } from '../../queryClient';
import { useSettingsStore } from '../../settings/settingsStore';
import { describeError } from '../../utils/errors';
import { ChangePasswordSection } from './ChangePasswordSection';

const confirm = (title: string, message: string, action: string) =>
  new Promise<boolean>(resolve =>
    Alert.alert(title, message, [
      {
        text: getStrings().common.cancel,
        style: 'cancel',
        onPress: () => resolve(false),
      },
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

/** One button per language, each labeled in its own language. */
function LanguagePicker() {
  const language = useSettingsStore(state => state.language);
  const setLanguage = useSettingsStore(state => state.setLanguage);
  return (
    <View style={styles.languages} accessibilityRole="radiogroup">
      {LANGUAGES.map(option => {
        const selected = option.code === language;
        return (
          <Pressable
            key={option.code}
            accessibilityRole="radio"
            accessibilityState={{ checked: selected }}
            onPress={() => setLanguage(option.code)}
            style={[styles.languageOption, selected && styles.languageActive]}
          >
            <Text
              style={[
                styles.languageText,
                selected && styles.languageTextActive,
              ]}
            >
              {option.label}
            </Text>
          </Pressable>
        );
      })}
    </View>
  );
}

export function SettingsScreen() {
  const t = useStrings().settings;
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
        throw new Error(t.allowNotifications);
      }
    },
    onError: err => setError(describeError(err)),
  });

  const invite = useMutation({
    mutationFn: () => familyApi.invite(family!.id),
    onSuccess: invitation =>
      void Share.share({
        message: t.inviteMessage(family?.name, invitation.token),
      }),
    onError: err => setError(describeError(err)),
  });

  const confirmServerChange = (url: string) =>
    confirm(
      t.changeServerTitle,
      t.changeServerMessage(url),
      t.changeServerConfirm,
    ).then(async confirmed => {
      if (confirmed) {
        await signOut();
      }
      return confirmed;
    });

  const confirmSignOut = async () => {
    if (await confirm(t.signOutTitle, t.signOutMessage, t.signOut)) {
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
      <Text style={styles.section}>{t.location}</Text>
      <SettingRow
        label={t.shareLocation}
        description={shareLocation ? t.sharingOn(family?.name) : t.sharingOff}
        value={shareLocation}
        onValueChange={value => {
          setError(null);
          setSharing.mutate(value);
        }}
        disabled={!sharing.data || setSharing.isPending}
      />

      <Text style={styles.section}>{t.notifications}</Text>
      <SettingRow
        label={t.familyAlerts}
        description={t.familyAlertsDescription}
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

      <Text style={styles.section}>{t.family}</Text>
      <Text style={styles.familyName}>{family?.name}</Text>
      <Button
        title={t.invite}
        variant="secondary"
        onPress={() => invite.mutate()}
        loading={invite.isPending}
        disabled={!family}
      />

      <Text style={styles.section}>{t.account}</Text>
      <ChangePasswordSection />

      <Text style={styles.section}>{t.language}</Text>
      <LanguagePicker />

      <Text style={styles.section}>{t.server}</Text>
      <ServerUrlField confirmChange={confirmServerChange} />

      <ErrorText message={error} />
      <View style={styles.signOut}>
        <Button
          title={t.signOut}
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
  languages: { flexDirection: 'row', gap: spacing.sm },
  languageOption: {
    borderWidth: 1,
    borderColor: colors.border,
    borderRadius: 16,
    paddingHorizontal: spacing.md,
    paddingVertical: spacing.xs + 2,
    backgroundColor: colors.surface,
  },
  languageActive: {
    backgroundColor: colors.primary,
    borderColor: colors.primary,
  },
  languageText: { color: colors.text, fontSize: 15 },
  languageTextActive: { color: colors.primaryText },
});
