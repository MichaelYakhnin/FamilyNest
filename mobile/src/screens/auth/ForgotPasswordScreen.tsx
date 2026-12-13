import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import { useMutation } from '@tanstack/react-query';
import React, { useState } from 'react';
import { StyleSheet, Text } from 'react-native';
import { authApi } from '../../api/endpoints';
import { passwordProblems } from '../../auth/passwordPolicy';
import { establishSession } from '../../auth/session';
import { Button } from '../../components/Button';
import { ErrorText, FormScreen } from '../../components/Screen';
import { TextField } from '../../components/TextField';
import { colors, spacing } from '../../components/theme';
import { useStrings } from '../../i18n';
import type { AuthStackParamList } from '../../navigation/types';
import { describeError, hasFieldError } from '../../utils/errors';

type Props = NativeStackScreenProps<AuthStackParamList, 'ForgotPassword'>;

const CODE_LENGTH = 6;

/**
 * Sets a new password with a one-time code that a family member created in
 * their app (member details > Reset password). Success signs the user in.
 */
export function ForgotPasswordScreen({ route }: Props) {
  const strings = useStrings();
  const t = strings.forgotPassword;
  const [email, setEmail] = useState(route.params?.email ?? '');
  const [code, setCode] = useState('');
  const [password, setPassword] = useState('');
  const [confirmation, setConfirmation] = useState('');
  const [localError, setLocalError] = useState<string | null>(null);

  const reset = useMutation({
    mutationFn: () =>
      authApi.resetPassword({
        email: email.trim(),
        code,
        newPassword: password,
      }),
    onSuccess: establishSession,
  });

  const submit = () => {
    const problems = passwordProblems(password);
    if (problems.length > 0) {
      setLocalError(strings.register.passwordNeeds(problems));
    } else if (password !== confirmation) {
      setLocalError(strings.register.passwordsDoNotMatch);
    } else {
      setLocalError(null);
      reset.mutate();
    }
  };

  const error =
    localError ??
    (reset.error
      ? hasFieldError(reset.error, 'code')
        ? t.invalidCode
        : describeError(reset.error)
      : null);

  return (
    <FormScreen>
      <Text style={styles.body}>{t.intro}</Text>
      <TextField
        label={strings.login.email}
        value={email}
        onChangeText={setEmail}
        autoCapitalize="none"
        autoComplete="email"
        keyboardType="email-address"
        textContentType="emailAddress"
      />
      <TextField
        label={t.code}
        value={code}
        onChangeText={text => setCode(text.replace(/\D/g, ''))}
        keyboardType="number-pad"
        maxLength={CODE_LENGTH}
        autoComplete="one-time-code"
        textContentType="oneTimeCode"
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
        title={t.setPassword}
        onPress={submit}
        loading={reset.isPending}
        disabled={!email.trim() || code.length !== CODE_LENGTH || !password}
      />
    </FormScreen>
  );
}

const styles = StyleSheet.create({
  body: {
    color: colors.text,
    fontSize: 16,
    lineHeight: 22,
    marginBottom: spacing.lg,
  },
  hint: { color: colors.muted, marginBottom: spacing.md },
});
