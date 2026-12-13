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
import { ForgotPasswordScreen } from '../src/screens/auth/ForgotPasswordScreen';

jest.mock(
  'react-native-safe-area-context',
  () => jest.requireActual('react-native-safe-area-context/jest/mock').default,
);

const testQueryClient = () =>
  new QueryClient({
    defaultOptions: {
      queries: { gcTime: Infinity, retry: false },
      mutations: { gcTime: Infinity },
    },
  });

const renderScreen = async (email?: string) => {
  await render(
    <QueryClientProvider client={testQueryClient()}>
      <ForgotPasswordScreen
        navigation={{} as never}
        route={{
          key: 'ForgotPassword',
          name: 'ForgotPassword',
          params: { email },
        }}
      />
    </QueryClientProvider>,
  );
};

const enterCodeAndPassword = async (code: string) => {
  await fireEvent.changeText(screen.getByLabelText('Reset code'), code);
  await fireEvent.changeText(
    screen.getByLabelText('New password'),
    'New-password-456',
  );
  await fireEvent.changeText(
    screen.getByLabelText('Confirm new password'),
    'New-password-456',
  );
  await fireEvent.press(
    screen.getByRole('button', { name: 'Set new password' }),
  );
};

afterEach(() => jest.restoreAllMocks());

it('sets the new password with a family code and signs in', async () => {
  const reset = jest.spyOn(authApi, 'resetPassword').mockResolvedValue({
    accessToken: 'h.eyJzdWIiOiJ1c2VyLTEifQ.s',
    refreshToken: 'refresh',
    accessTokenExpiresAt: new Date(Date.now() + 900_000).toISOString(),
    refreshTokenExpiresAt: new Date(Date.now() + 86_400_000).toISOString(),
    emailVerified: false,
  });
  await renderScreen(' parent@example.com ');
  expect(screen.getByText(/Ask a family member/)).toBeTruthy();

  // Non-digits are dropped from the code field.
  await enterCodeAndPassword('12 34-56');

  await waitFor(() => expect(useAuthStore.getState().status).toBe('signedIn'));
  expect(reset).toHaveBeenCalledWith({
    email: 'parent@example.com',
    code: '123456',
    newPassword: 'New-password-456',
  });
});

it('explains a wrong or expired code', async () => {
  jest.spyOn(authApi, 'resetPassword').mockRejectedValue(
    Object.assign(new Error('400'), {
      isAxiosError: true,
      response: { status: 400, data: { errors: { code: ['wrong'] } } },
    }),
  );
  await renderScreen('parent@example.com');

  await enterCodeAndPassword('000000');

  expect(
    await screen.findByText(/The code is wrong or has expired/),
  ).toBeTruthy();
});
