import React, { useState } from 'react';
import { StyleSheet, Text, View } from 'react-native';
import { normalizeServerUrl } from '../settings/serverUrl';
import { useSettingsStore } from '../settings/settingsStore';
import { Button } from './Button';
import { ErrorText } from './Screen';
import { TextField } from './TextField';
import { colors, spacing } from './theme';

interface ServerUrlFieldProps {
  /** Called with the normalized URL before saving; return false to cancel. */
  confirmChange?: (url: string) => Promise<boolean>;
}

export function ServerUrlField({ confirmChange }: ServerUrlFieldProps) {
  const serverUrl = useSettingsStore(state => state.serverUrl);
  const setServerUrl = useSettingsStore(state => state.setServerUrl);
  const [editing, setEditing] = useState(false);
  const [value, setValue] = useState(serverUrl);
  const [error, setError] = useState<string | null>(null);

  const save = async () => {
    const normalized = normalizeServerUrl(value);
    if (!normalized) {
      setError('Enter a URL starting with http:// or https://');
      return;
    }
    if (
      normalized !== serverUrl &&
      confirmChange &&
      !(await confirmChange(normalized))
    ) {
      return;
    }
    setServerUrl(normalized);
    setValue(normalized);
    setError(null);
    setEditing(false);
  };

  if (!editing) {
    return (
      <View style={styles.row}>
        <View style={styles.flex}>
          <Text style={styles.label}>Server</Text>
          <Text style={styles.value} numberOfLines={1}>
            {serverUrl}
          </Text>
        </View>
        <Button
          title="Change"
          variant="secondary"
          onPress={() => {
            setValue(serverUrl);
            setEditing(true);
          }}
        />
      </View>
    );
  }

  return (
    <View>
      <TextField
        label="Server URL"
        value={value}
        onChangeText={setValue}
        autoCapitalize="none"
        autoCorrect={false}
        keyboardType="url"
        placeholder="https://familynest.example.com"
      />
      <ErrorText message={error} />
      <Button title="Save server" onPress={() => void save()} />
      <Button
        title="Cancel"
        variant="secondary"
        onPress={() => setEditing(false)}
      />
    </View>
  );
}

const styles = StyleSheet.create({
  row: { flexDirection: 'row', alignItems: 'center', gap: spacing.sm },
  flex: { flex: 1 },
  label: { color: colors.muted, fontSize: 13 },
  value: { color: colors.text, fontSize: 15 },
});
