import { useMutation } from '@tanstack/react-query';
import React, { useState } from 'react';
import { StyleSheet, Text } from 'react-native';
import { familyApi } from '../../api/endpoints';
import type { Family } from '../../api/types';
import { signOut } from '../../auth/signOut';
import { Button } from '../../components/Button';
import { ErrorText, FormScreen } from '../../components/Screen';
import { TextField } from '../../components/TextField';
import { colors, spacing } from '../../components/theme';
import { useStrings } from '../../i18n';
import { queryClient, queryKeys } from '../../queryClient';
import { describeError, isHttpStatus } from '../../utils/errors';

const showFamily = (family: Family) =>
  queryClient.setQueryData<Family[]>(queryKeys.families, [family]);

/** Shown after sign-in until the user belongs to a family. */
export function FamilySetupScreen() {
  const t = useStrings().familySetup;
  const [name, setName] = useState('');
  const [token, setToken] = useState('');

  const create = useMutation({
    mutationFn: () => familyApi.create(name.trim()),
    onSuccess: showFamily,
  });
  const join = useMutation({
    mutationFn: () => familyApi.join(token.trim()),
    onSuccess: showFamily,
  });

  const joinError = join.error
    ? isHttpStatus(join.error, 404)
      ? t.invalidInvitation
      : describeError(join.error)
    : null;

  return (
    <FormScreen>
      <Text style={styles.title}>{t.title}</Text>
      <Text style={styles.section}>{t.newFamily}</Text>
      <TextField
        label={t.familyName}
        value={name}
        onChangeText={setName}
        maxLength={100}
      />
      <ErrorText message={create.error ? describeError(create.error) : null} />
      <Button
        title={t.create}
        onPress={() => create.mutate()}
        loading={create.isPending}
        disabled={!name.trim()}
      />

      <Text style={styles.section}>{t.orJoin}</Text>
      <TextField
        label={t.invitationCode}
        value={token}
        onChangeText={setToken}
        autoCapitalize="none"
        autoCorrect={false}
      />
      <ErrorText message={joinError} />
      <Button
        title={t.join}
        onPress={() => join.mutate()}
        loading={join.isPending}
        disabled={!token.trim()}
      />

      <Button
        title={t.signOut}
        variant="secondary"
        onPress={() => void signOut()}
      />
    </FormScreen>
  );
}

const styles = StyleSheet.create({
  title: { fontSize: 24, fontWeight: '700', color: colors.text },
  section: {
    fontSize: 17,
    fontWeight: '600',
    color: colors.text,
    marginTop: spacing.lg,
    marginBottom: spacing.sm,
  },
});
