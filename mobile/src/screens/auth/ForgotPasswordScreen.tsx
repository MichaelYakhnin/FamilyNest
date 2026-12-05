import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import React from 'react';
import { StyleSheet, Text } from 'react-native';
import { Button } from '../../components/Button';
import { FormScreen } from '../../components/Screen';
import { colors, spacing } from '../../components/theme';
import { useStrings } from '../../i18n';
import type { AuthStackParamList } from '../../navigation/types';

type Props = NativeStackScreenProps<AuthStackParamList, 'ForgotPassword'>;

/**
 * Placeholder: the API does not offer password reset yet (email delivery is
 * not implemented server-side), so this screen explains what to do instead.
 */
export function ForgotPasswordScreen({ navigation }: Props) {
  const t = useStrings().forgotPassword;
  return (
    <FormScreen>
      <Text style={styles.title}>{t.title}</Text>
      <Text style={styles.body}>{t.body}</Text>
      <Button title={t.back} onPress={() => navigation.goBack()} />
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
