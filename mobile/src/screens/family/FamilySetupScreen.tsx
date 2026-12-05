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
import { queryClient, queryKeys } from '../../queryClient';
import { describeError, isHttpStatus } from '../../utils/errors';

const showFamily = (family: Family) =>
  queryClient.setQueryData<Family[]>(queryKeys.families, [family]);

/** Shown after sign-in until the user belongs to a family. */
export function FamilySetupScreen() {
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
      ? 'This invitation is invalid or has expired. Ask for a new one.'
      : describeError(join.error)
    : null;

  return (
    <FormScreen>
      <Text style={styles.title}>Set up your family</Text>
      <Text style={styles.section}>Start a new family</Text>
      <TextField
        label="Family name"
        value={name}
        onChangeText={setName}
        maxLength={100}
      />
      <ErrorText message={create.error ? describeError(create.error) : null} />
      <Button
        title="Create family"
        onPress={() => create.mutate()}
        loading={create.isPending}
        disabled={!name.trim()}
      />

      <Text style={styles.section}>Or join with an invitation</Text>
      <TextField
        label="Invitation code"
        value={token}
        onChangeText={setToken}
        autoCapitalize="none"
        autoCorrect={false}
      />
      <ErrorText message={joinError} />
      <Button
        title="Join family"
        onPress={() => join.mutate()}
        loading={join.isPending}
        disabled={!token.trim()}
      />

      <Button
        title="Sign out"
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
