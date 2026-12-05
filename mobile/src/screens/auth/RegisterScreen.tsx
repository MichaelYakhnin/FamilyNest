import { useMutation } from '@tanstack/react-query';
import React, { useState } from 'react';
import { StyleSheet, Text } from 'react-native';
import { authApi } from '../../api/endpoints';
import { establishSession } from '../../auth/session';
import { Button } from '../../components/Button';
import { ErrorText, FormScreen } from '../../components/Screen';
import { TextField } from '../../components/TextField';
import { colors, spacing } from '../../components/theme';
import { passwordProblems } from '../../auth/passwordPolicy';
import { describeError } from '../../utils/errors';

export function RegisterScreen() {
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [confirmation, setConfirmation] = useState('');
  const [localError, setLocalError] = useState<string | null>(null);

  const register = useMutation({
    mutationFn: () => authApi.register({ email: email.trim(), password }),
    onSuccess: establishSession,
  });

  const submit = () => {
    const problems = passwordProblems(password);
    if (problems.length > 0) {
      setLocalError(`Password needs ${problems.join(', ')}.`);
    } else if (password !== confirmation) {
      setLocalError('Passwords do not match.');
    } else {
      setLocalError(null);
      register.mutate();
    }
  };

  return (
    <FormScreen>
      <Text style={styles.hint}>
        Use at least 12 characters with upper and lower case letters, a digit
        and a symbol.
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
        autoComplete="new-password"
        textContentType="newPassword"
      />
      <TextField
        label="Confirm password"
        value={confirmation}
        onChangeText={setConfirmation}
        secureTextEntry
        textContentType="newPassword"
        onSubmitEditing={submit}
      />
      <ErrorText
        message={
          localError ??
          (register.error
            ? describeError(register.error, 'Registration failed.')
            : null)
        }
      />
      <Button
        title="Create account"
        onPress={submit}
        loading={register.isPending}
        disabled={!email.trim() || !password}
      />
    </FormScreen>
  );
}

const styles = StyleSheet.create({
  hint: { color: colors.muted, marginBottom: spacing.md },
});
