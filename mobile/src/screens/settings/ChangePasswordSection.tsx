import { useMutation } from '@tanstack/react-query';
import React, { useState } from 'react';
import { StyleSheet, Text } from 'react-native';
import { authApi } from '../../api/endpoints';
import { passwordProblems } from '../../auth/passwordPolicy';
import { establishSession } from '../../auth/session';
import { Button } from '../../components/Button';
import { ErrorText } from '../../components/Screen';
import { TextField } from '../../components/TextField';
import { colors, spacing } from '../../components/theme';
import { useStrings } from '../../i18n';
import { describeError, hasFieldError } from '../../utils/errors';

/**
 * Settings > Account: changes the password with the current one. The server
 * signs out other devices and returns a new session for this one.
 */
export function ChangePasswordSection() {
  const strings = useStrings();
  const t = strings.settings;
  const [open, setOpen] = useState(false);
  const [current, setCurrent] = useState('');
  const [password, setPassword] = useState('');
  const [confirmation, setConfirmation] = useState('');
  const [localError, setLocalError] = useState<string | null>(null);

  const change = useMutation({
    mutationFn: () =>
      authApi.changePassword({
        currentPassword: current,
        newPassword: password,
      }),
    onSuccess: async session => {
      await establishSession(session);
      setOpen(false);
      setCurrent('');
      setPassword('');
      setConfirmation('');
    },
  });

  if (!open) {
    return (
      <>
        {change.isSuccess ? (
          <Text style={styles.done}>{t.passwordChanged}</Text>
        ) : null}
        <Button
          title={t.changePassword}
          variant="secondary"
          onPress={() => {
            change.reset();
            setOpen(true);
          }}
        />
      </>
    );
  }

  const submit = () => {
    const problems = passwordProblems(password);
    if (problems.length > 0) {
      setLocalError(strings.register.passwordNeeds(problems));
    } else if (password !== confirmation) {
      setLocalError(strings.register.passwordsDoNotMatch);
    } else {
      setLocalError(null);
      change.mutate();
    }
  };

  const error =
    localError ??
    (change.error
      ? hasFieldError(change.error, 'currentPassword')
        ? t.wrongCurrentPassword
        : describeError(change.error)
      : null);

  return (
    <>
      <TextField
        label={t.currentPassword}
        value={current}
        onChangeText={setCurrent}
        secureTextEntry
        autoComplete="current-password"
        textContentType="password"
      />
      <TextField
        label={t.newPassword}
        value={password}
        onChangeText={setPassword}
        secureTextEntry
        autoComplete="new-password"
        textContentType="newPassword"
      />
      <TextField
        label={t.confirmPassword}
        value={confirmation}
        onChangeText={setConfirmation}
        secureTextEntry
        textContentType="newPassword"
        onSubmitEditing={submit}
      />
      <Text style={styles.hint}>{strings.register.hint}</Text>
      <ErrorText message={error} />
      <Button
        title={t.saveNewPassword}
        onPress={submit}
        loading={change.isPending}
        disabled={!current || !password}
      />
      <Button
        title={strings.common.cancel}
        variant="secondary"
        onPress={() => {
          setLocalError(null);
          setOpen(false);
        }}
      />
    </>
  );
}

const styles = StyleSheet.create({
  hint: { color: colors.muted, marginBottom: spacing.md },
  done: { color: colors.text, marginBottom: spacing.sm },
});
