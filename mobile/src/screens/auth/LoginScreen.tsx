import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import { useMutation } from '@tanstack/react-query';
import React, { useState } from 'react';
import { StyleSheet, Text, View } from 'react-native';
import { authApi } from '../../api/endpoints';
import { establishSession } from '../../auth/session';
import { Button } from '../../components/Button';
import { ErrorText, FormScreen } from '../../components/Screen';
import { ServerUrlField } from '../../components/ServerUrlField';
import { TextField } from '../../components/TextField';
import { colors, spacing } from '../../components/theme';
import { useStrings } from '../../i18n';
import type { AuthStackParamList } from '../../navigation/types';
import { describeError, isHttpStatus } from '../../utils/errors';

type Props = NativeStackScreenProps<AuthStackParamList, 'Login'>;

export function LoginScreen({ navigation }: Props) {
  const t = useStrings().login;
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');

  const login = useMutation({
    mutationFn: () => authApi.login({ email: email.trim(), password }),
    onSuccess: establishSession,
  });

  const error = login.error
    ? isHttpStatus(login.error, 401)
      ? t.invalidCredentials
      : describeError(login.error)
    : null;

  return (
    <FormScreen>
      <Text style={styles.title}>FamilyNest</Text>
      <Text style={styles.subtitle}>{t.subtitle}</Text>
      <TextField
        label={t.email}
        value={email}
        onChangeText={setEmail}
        autoCapitalize="none"
        autoComplete="email"
        keyboardType="email-address"
        textContentType="emailAddress"
      />
      <TextField
        label={t.password}
        value={password}
        onChangeText={setPassword}
        secureTextEntry
        autoComplete="password"
        textContentType="password"
        onSubmitEditing={() => login.mutate()}
      />
      <ErrorText message={error} />
      <Button
        title={t.signIn}
        onPress={() => login.mutate()}
        loading={login.isPending}
        disabled={!email.trim() || !password}
      />
      <Button
        title={t.createAccount}
        variant="secondary"
        onPress={() => navigation.navigate('Register')}
      />
      <Button
        title={t.forgotPassword}
        variant="secondary"
        onPress={() =>
          navigation.navigate('ForgotPassword', {
            email: email.trim() || undefined,
          })
        }
      />
      <View style={styles.server}>
        <ServerUrlField />
      </View>
    </FormScreen>
  );
}

const styles = StyleSheet.create({
  title: {
    fontSize: 32,
    fontWeight: '700',
    color: colors.primary,
    marginTop: spacing.lg,
  },
  subtitle: { color: colors.muted, marginBottom: spacing.lg },
  server: { marginTop: 'auto', paddingTop: spacing.lg },
});
