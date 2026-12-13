import { useMutation } from '@tanstack/react-query';
import React from 'react';
import { Alert, Pressable, Share, StyleSheet, Text } from 'react-native';
import { authApi } from '../../api/endpoints';
import { colors, spacing } from '../../components/theme';
import { getStrings, useStrings } from '../../i18n';
import { describeError, isHttpStatus } from '../../utils/errors';
import { formatTime } from '../../utils/format';

/**
 * For a family member who forgot their password: creates a one-time code to
 * pass on; they enter it under "Forgot password?" on the sign-in screen.
 */
export function ResetPasswordLink({
  userId,
  name,
}: {
  userId: string;
  name: string;
}) {
  const t = useStrings().member;

  const create = useMutation({
    mutationFn: () => authApi.createResetCode(userId),
    onSuccess: ({ code, expiresAt }) => {
      const strings = getStrings();
      Alert.alert(
        strings.member.resetCodeTitle,
        strings.member.resetCodeMessage(code, formatTime(expiresAt)),
        [
          {
            text: strings.member.shareCode,
            onPress: () =>
              void Share.share({
                message: strings.member.resetCodeShareText(code),
              }),
          },
          { text: 'OK' },
        ],
      );
    },
    onError: error =>
      Alert.alert(
        getStrings().member.resetPassword,
        isHttpStatus(error, 429)
          ? getStrings().member.tooManyCodes
          : describeError(error),
      ),
  });

  const confirm = () =>
    Alert.alert(t.resetPasswordTitle, t.resetPasswordMessage(name), [
      { text: getStrings().common.cancel, style: 'cancel' },
      { text: t.createCode, onPress: () => create.mutate() },
    ]);

  return (
    <Pressable
      accessibilityRole="button"
      accessibilityState={{ busy: create.isPending }}
      disabled={create.isPending}
      onPress={confirm}
      hitSlop={8}
    >
      <Text style={[styles.link, create.isPending && styles.busy]}>
        {t.resetPassword}
      </Text>
    </Pressable>
  );
}

const styles = StyleSheet.create({
  link: {
    color: colors.primary,
    fontWeight: '600',
    paddingVertical: spacing.xs,
  },
  busy: { opacity: 0.5 },
});
