import { HeaderHeightContext } from '@react-navigation/elements';
import React, { type ReactNode, useContext } from 'react';
import {
  ActivityIndicator,
  KeyboardAvoidingView,
  type KeyboardAvoidingViewProps,
  ScrollView,
  StyleSheet,
  Text,
  View,
} from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';
import { useStrings } from '../i18n';
import { Button } from './Button';
import { colors, spacing } from './theme';

/**
 * Moves content above the keyboard. Android apps draw edge to edge, so the
 * window no longer resizes for the keyboard there either. The view measures
 * its position relative to its parent; the offset adds the navigation header
 * above it (0 on screens without one).
 */
export function KeyboardAwareView(props: KeyboardAvoidingViewProps) {
  const headerHeight = useContext(HeaderHeightContext) ?? 0;
  return (
    <KeyboardAvoidingView
      behavior="padding"
      keyboardVerticalOffset={headerHeight}
      {...props}
    />
  );
}

/** A scrollable, keyboard-aware form screen. */
export function FormScreen({ children }: { children: ReactNode }) {
  return (
    <SafeAreaView style={styles.flex} edges={['bottom', 'left', 'right']}>
      <KeyboardAwareView style={styles.flex}>
        <ScrollView
          contentContainerStyle={styles.content}
          keyboardShouldPersistTaps="handled"
        >
          {children}
        </ScrollView>
      </KeyboardAwareView>
    </SafeAreaView>
  );
}

export function LoadingView() {
  return (
    <View style={styles.center}>
      <ActivityIndicator size="large" color={colors.primary} />
    </View>
  );
}

export function ErrorView({
  message,
  onRetry,
}: {
  message: string;
  onRetry?: () => void;
}) {
  const t = useStrings();
  return (
    <View style={styles.center}>
      <Text style={styles.error}>{message}</Text>
      {onRetry && (
        <Button
          title={t.common.tryAgain}
          variant="secondary"
          onPress={onRetry}
        />
      )}
    </View>
  );
}

export function ErrorText({ message }: { message: string | null }) {
  return message ? (
    <Text accessibilityRole="alert" style={styles.error}>
      {message}
    </Text>
  ) : null;
}

const styles = StyleSheet.create({
  flex: { flex: 1, backgroundColor: colors.background },
  content: { padding: spacing.lg, flexGrow: 1 },
  center: {
    flex: 1,
    alignItems: 'center',
    justifyContent: 'center',
    padding: spacing.lg,
    backgroundColor: colors.background,
  },
  error: {
    color: colors.danger,
    marginVertical: spacing.sm,
    textAlign: 'center',
  },
});
