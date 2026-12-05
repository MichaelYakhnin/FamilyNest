import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import React from 'react';
import { StyleSheet, Text } from 'react-native';
import { Button } from '../../components/Button';
import { FormScreen } from '../../components/Screen';
import { colors, spacing } from '../../components/theme';
import type { AuthStackParamList } from '../../navigation/types';

type Props = NativeStackScreenProps<AuthStackParamList, 'ForgotPassword'>;

/**
 * Placeholder: the API does not offer password reset yet (email delivery is
 * not implemented server-side), so this screen explains what to do instead.
 */
export function ForgotPasswordScreen({ navigation }: Props) {
  return (
    <FormScreen>
      <Text style={styles.title}>Reset your password</Text>
      <Text style={styles.body}>
        Password reset by email is not available on this server yet. Ask the
        person who runs your FamilyNest server to help you recover your account,
        or create a new account and join your family again with an invitation.
      </Text>
      <Button title="Back to sign in" onPress={() => navigation.goBack()} />
    </FormScreen>
  );
}

const styles = StyleSheet.create({
  title: {
    fontSize: 22,
    fontWeight: '700',
    color: colors.text,
    marginBottom: spacing.md,
  },
  body: {
    color: colors.text,
    fontSize: 16,
    lineHeight: 22,
    marginBottom: spacing.lg,
  },
});
