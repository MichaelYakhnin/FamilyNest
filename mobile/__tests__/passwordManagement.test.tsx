import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import {
  fireEvent,
  render,
  screen,
  waitFor,
} from '@testing-library/react-native';
import React from 'react';
import { Alert, Share } from 'react-native';
import { authApi } from '../src/api/endpoints';
import { useAuthStore } from '../src/auth/session';
import { ResetPasswordLink } from '../src/screens/map/ResetPasswordLink';
import { ChangePasswordSection } from '../src/screens/settings/ChangePasswordSection';

const testQueryClient = () =>
  new QueryClient({
    defaultOptions: {
      queries: { gcTime: Infinity, retry: false },
      mutations: { gcTime: Infinity },
    },
  });

const withQueries = (element: React.ReactElement) =>
  render(
    <QueryClientProvider client={testQueryClient()}>
      {element}
    </QueryClientProvider>,
  );

const httpError = (status: number, data: object = {}) =>
  Object.assign(new Error(String(status)), {
    isAxiosError: true,
    response: { status, data },
  });

/** Presses the alert button with this text in the most recent Alert.alert call. */
const pressAlertButton = (alert: jest.SpyInstance, text: string) => {
  const buttons = alert.mock.calls.at(-1)?.[2] as
    | { text: string; onPress?: () => void }[]
    | undefined;
  buttons?.find(button => button.text === text)?.onPress?.();
};

afterEach(() => jest.restoreAllMocks());

describe('ChangePasswordSection', () => {
  const fill = async (current: string) => {
    await fireEvent.press(
      screen.getByRole('button', { name: 'Change password' }),
    );
    await fireEvent.changeText(
      screen.getByLabelText('Current password'),
      current,
    );
    await fireEvent.changeText(
      screen.getByLabelText('New password'),
      'New-password-456',
    );
    await fireEvent.changeText(
      screen.getByLabelText('Confirm new password'),
      'New-password-456',
    );
    await fireEvent.press(
      screen.getByRole('button', { name: 'Save new password' }),
    );
  };

  it('changes the password and keeps this device signed in', async () => {
    const change = jest.spyOn(authApi, 'changePassword').mockResolvedValue({
      accessToken: 'h.eyJzdWIiOiJ1c2VyLTIifQ.s',
      refreshToken: 'new-refresh',
      accessTokenExpiresAt: new Date(Date.now() + 900_000).toISOString(),
      refreshTokenExpiresAt: new Date(Date.now() + 86_400_000).toISOString(),
      emailVerified: false,
    });
    await withQueries(<ChangePasswordSection />);

    await fill('Old-password-123');

    expect(await screen.findByText(/Password changed/)).toBeTruthy();
    expect(change).toHaveBeenCalledWith({
      currentPassword: 'Old-password-123',
      newPassword: 'New-password-456',
    });
    expect(useAuthStore.getState().session?.refreshToken).toBe('new-refresh');
  });

  it('explains a wrong current password', async () => {
    jest
      .spyOn(authApi, 'changePassword')
      .mockRejectedValue(
        httpError(400, { errors: { currentPassword: ['wrong'] } }),
      );
    await withQueries(<ChangePasswordSection />);

    await fill('wrong');

    expect(
      await screen.findByText(/The current password is wrong/),
    ).toBeTruthy();
  });
});

describe('ResetPasswordLink', () => {
  it('creates a code after confirming and offers to share it', async () => {
    const alert = jest.spyOn(Alert, 'alert').mockImplementation(() => {});
    const share = jest
      .spyOn(Share, 'share')
      .mockResolvedValue({ action: 'sharedAction', activityType: undefined });
    const create = jest.spyOn(authApi, 'createResetCode').mockResolvedValue({
      code: '123456',
      expiresAt: new Date(Date.now() + 3_600_000).toISOString(),
    });
    await withQueries(<ResetPasswordLink userId="user-2" name="Noa" />);

    await fireEvent.press(
      screen.getByRole('button', { name: 'Reset password' }),
    );
    expect(alert).toHaveBeenLastCalledWith(
      'Reset password?',
      expect.stringContaining('Noa'),
      expect.any(Array),
    );
    expect(create).not.toHaveBeenCalled();

    pressAlertButton(alert, 'Create code');
    await waitFor(() =>
      expect(alert).toHaveBeenLastCalledWith(
        'Password reset code',
        expect.stringContaining('123456'),
        expect.any(Array),
      ),
    );
    expect(create).toHaveBeenCalledWith('user-2');

    pressAlertButton(alert, 'Share');
    expect(share).toHaveBeenCalledWith({
      message: expect.stringContaining('123456'),
    });
  });

  it('says when the daily limit is reached', async () => {
    const alert = jest.spyOn(Alert, 'alert').mockImplementation(() => {});
    jest.spyOn(authApi, 'createResetCode').mockRejectedValue(httpError(429));
    await withQueries(<ResetPasswordLink userId="user-2" name="Noa" />);

    await fireEvent.press(
      screen.getByRole('button', { name: 'Reset password' }),
    );
    pressAlertButton(alert, 'Create code');

    await waitFor(() =>
      expect(alert).toHaveBeenLastCalledWith(
        'Reset password',
        expect.stringMatching(/most reset codes allowed today/),
      ),
    );
  });
});
