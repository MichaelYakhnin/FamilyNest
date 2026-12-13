import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import {
  fireEvent,
  render,
  screen,
  waitFor,
} from '@testing-library/react-native';
import React from 'react';
import { authApi } from '../src/api/endpoints';
import { useAuthStore } from '../src/auth/session';
import { LoginScreen } from '../src/screens/auth/LoginScreen';

jest.mock(
  'react-native-safe-area-context',
  () => jest.requireActual('react-native-safe-area-context/jest/mock').default,
);

// gcTime: Infinity stops React Query from scheduling cache-cleanup timers
// that would outlive the test.
const testQueryClient = () =>
  new QueryClient({
    defaultOptions: {
      queries: { gcTime: Infinity, retry: false },
      mutations: { gcTime: Infinity },
    },
  });

const renderLogin = async () => {
  const navigation = { navigate: jest.fn() };
  await render(
    <QueryClientProvider client={testQueryClient()}>
      <LoginScreen
        navigation={navigation as never}
        route={{ key: 'Login', name: 'Login' }}
      />
    </QueryClientProvider>,
  );
  return navigation;
};

afterEach(() => jest.restoreAllMocks());

it('signs in with the entered credentials and stores the session', async () => {
  const login = jest.spyOn(authApi, 'login').mockResolvedValue({
    accessToken: 'h.eyJzdWIiOiJ1c2VyLTEifQ.s',
    refreshToken: 'refresh',
    accessTokenExpiresAt: new Date(Date.now() + 900_000).toISOString(),
    refreshTokenExpiresAt: new Date(Date.now() + 86_400_000).toISOString(),
    emailVerified: false,
  });
  await renderLogin();

  await fireEvent.changeText(
    screen.getByLabelText('Email'),
    ' parent@example.com ',
  );
  await fireEvent.changeText(
    screen.getByLabelText('Password'),
    'StrongPassword!123',
  );
  await fireEvent.press(screen.getByRole('button', { name: 'Sign in' }));

  await waitFor(() => expect(useAuthStore.getState().status).toBe('signedIn'));
  expect(login).toHaveBeenCalledWith({
    email: 'parent@example.com',
    password: 'StrongPassword!123',
  });
  expect(useAuthStore.getState().userId).toBe('user-1');
});

it('explains rejected credentials', async () => {
  const error = Object.assign(new Error('401'), {
    isAxiosError: true,
    response: { status: 401, data: {} },
  });
  jest.spyOn(authApi, 'login').mockRejectedValue(error);
  await renderLogin();

  await fireEvent.changeText(
    screen.getByLabelText('Email'),
    'parent@example.com',
  );
  await fireEvent.changeText(screen.getByLabelText('Password'), 'wrong');
  await fireEvent.press(screen.getByRole('button', { name: 'Sign in' }));

  expect(await screen.findByText(/Incorrect email or password/)).toBeTruthy();
});

it('opens registration and password help', async () => {
  const navigation = await renderLogin();

  await fireEvent.press(
    screen.getByRole('button', { name: 'Create an account' }),
  );
  await fireEvent.press(
    screen.getByRole('button', { name: 'Forgot password?' }),
  );

  expect(navigation.navigate).toHaveBeenNthCalledWith(1, 'Register');
  expect(navigation.navigate).toHaveBeenNthCalledWith(2, 'ForgotPassword', {
    email: undefined,
  });
});
