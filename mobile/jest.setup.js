/* eslint-env jest */

jest.mock('@react-native-async-storage/async-storage', () =>
  require('@react-native-async-storage/async-storage/jest'),
);

// In-memory keychain.
jest.mock('react-native-keychain', () => {
  const items = new Map();
  return {
    ACCESSIBLE: {
      AFTER_FIRST_UNLOCK_THIS_DEVICE_ONLY:
        'AccessibleAfterFirstUnlockThisDeviceOnly',
    },
    setGenericPassword: jest.fn(async (username, password, options = {}) => {
      items.set(options.service ?? 'default', { username, password });
      return { service: options.service, storage: 'test' };
    }),
    getGenericPassword: jest.fn(async (options = {}) => {
      const item = items.get(options.service ?? 'default');
      return item
        ? { ...item, service: options.service, storage: 'test' }
        : false;
    }),
    resetGenericPassword: jest.fn(async (options = {}) =>
      items.delete(options.service ?? 'default'),
    ),
  };
});

// Tests assert English text regardless of the machine's locale.
require('./src/settings/settingsStore').useSettingsStore.setState({
  language: 'en',
});
