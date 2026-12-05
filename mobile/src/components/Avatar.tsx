import React from 'react';
import { StyleSheet, Text, View } from 'react-native';
import { useStrings } from '../i18n';
import { initials } from '../utils/format';
import { colors } from './theme';

export function Avatar({
  name,
  size = 40,
  dimmed,
}: {
  name: string;
  size?: number;
  dimmed?: boolean;
}) {
  const t = useStrings();
  return (
    <View
      accessibilityLabel={t.common.avatar(name)}
      style={[
        styles.circle,
        { width: size, height: size, borderRadius: size / 2 },
        dimmed && styles.dimmed,
      ]}
    >
      <Text style={[styles.text, { fontSize: size * 0.4 }]}>
        {initials(name)}
      </Text>
    </View>
  );
}

const styles = StyleSheet.create({
  circle: {
    backgroundColor: colors.primary,
    alignItems: 'center',
    justifyContent: 'center',
    borderWidth: 2,
    borderColor: colors.surface,
  },
  dimmed: { backgroundColor: colors.muted },
  text: { color: colors.primaryText, fontWeight: '700' },
});
