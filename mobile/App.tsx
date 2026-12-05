import { QueryClientProvider } from '@tanstack/react-query';
import React, { useEffect } from 'react';
import { StatusBar } from 'react-native';
import { SafeAreaProvider } from 'react-native-safe-area-context';
import { restoreSession } from './src/auth/session';
import { RootNavigator } from './src/navigation/RootNavigator';
import { queryClient } from './src/queryClient';
import { waitForSettings } from './src/settings/settingsStore';

export default function App() {
  useEffect(() => {
    waitForSettings().then(restoreSession);
  }, []);

  return (
    <SafeAreaProvider>
      <QueryClientProvider client={queryClient}>
        <StatusBar barStyle="dark-content" />
        <RootNavigator />
      </QueryClientProvider>
    </SafeAreaProvider>
  );
}
