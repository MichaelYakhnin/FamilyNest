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
import type { AuthStackParamList } from '../../navigation/types';
import { describeError, isHttpStatus } from '../../utils/errors';

type Props = NativeStackScreenProps<AuthStackParamList, 'Login'>;

export function LoginScreen({ navigation }: Props) {
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');

  const login = useMutation({
    mutationFn: () => authApi.login({ email: email.trim(), password }),
    onSuccess: establishSession,
  });

  const error = login.error
    ? isHttpStatus(login.error, 401)
      ? 'Incorrect email or password, or the account is temporarily locked.'
      : describeError(login.error)
    : null;

  return (
    <FormScreen>
      <Text style={styles.title}>FamilyNest</Text>
      <Text style={styles.subtitle}>
        Sign in to see your family on the map.
      </Text>
      <TextField
        label="Email"
        value={email}
        onChangeText={setEmail}
        autoCapitalize="none"
        autoComplete="email"
        keyboardType="email-address"
        textContentType="emailAddress"
      />
      <TextField
        label="Password"
        value={password}
        onChangeText={setPassword}
        secureTextEntry
        autoComplete="password"
        textContentType="password"
        onSubmitEditing={() => login.mutate()}
      />
      <ErrorText message={error} />
      <Button
        title="Sign in"
        onPress={() => login.mutate()}
        loading={login.isPending}
        disabled={!email.trim() || !password}
      />
      <Button
        title="Create an account"
        variant="secondary"
        onPress={() => navigation.navigate('Register')}
      />
      <Button
        title="Forgot password?"
        variant="secondary"
        onPress={() => navigation.navigate('ForgotPassword')}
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
