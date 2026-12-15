import { locationApi } from '../src/api/endpoints';
import { useAuthStore } from '../src/auth/session';
import { handleNativeLocation } from '../src/location/tracking';
import { queryClient, queryKeys } from '../src/queryClient';

jest.mock('react-native-familynest-location', () => ({
  isLocationTrackingEnabled: jest.fn(async () => true),
  registerLocationHandler: jest.fn(),
  startLocationTracking: jest.fn(async () => undefined),
  stopLocationTracking: jest.fn(async () => undefined),
}));
jest.mock('../src/settings/settingsStore', () => ({
  ...jest.requireActual('../src/settings/settingsStore'),
  waitForSettings: jest.fn(async () => undefined),
}));

const native = jest.requireMock('react-native-familynest-location');

const at = (minutes: number, metersNorth = 0) => ({
  latitude: 32.0853 + metersNorth / 111_195,
  longitude: 34.7818,
  accuracy: 8,
  timestamp: Date.UTC(2026, 11, 5, 12, minutes),
  battery: 0.42,
});

const signIn = () =>
  useAuthStore.setState({
    status: 'signedIn',
    session: null,
    userId: 'user-1',
  });

beforeEach(() => {
  jest.clearAllMocks();
  queryClient.clear();
});
afterEach(() => jest.restoreAllMocks());

it('uploads by the 50 m / 5 minute rule', async () => {
  signIn();
  const upload = jest.spyOn(locationApi, 'upload').mockResolvedValue(undefined);

  await handleNativeLocation(at(0)); // first reading
  await handleNativeLocation(at(1, 20)); // too close, too soon
  await handleNativeLocation(at(2, 80)); // moved > 50 m
  await handleNativeLocation(at(7, 80)); // 5 minutes passed

  expect(upload).toHaveBeenCalledTimes(3);
  expect(upload).toHaveBeenNthCalledWith(1, {
    latitude: 32.0853,
    longitude: 34.7818,
    accuracy: 8,
    batteryLevel: 42,
    recordedAt: '2026-12-05T12:00:00.000Z',
  });
});

it('uploads a batch of fixes in order, none dropped', async () => {
  signIn();
  const recorded: string[] = [];
  jest.spyOn(locationApi, 'upload').mockImplementation(async body => {
    await new Promise<void>(resolve => setTimeout(resolve, 5));
    recorded.push(body.recordedAt);
  });

  // Delivered together, as a batch: each one is 100 m further.
  await Promise.all([
    handleNativeLocation(at(100)),
    handleNativeLocation(at(101, 100)),
    handleNativeLocation(at(102, 200)),
  ]);

  expect(recorded).toEqual([
    '2026-12-05T13:40:00.000Z',
    '2026-12-05T13:41:00.000Z',
    '2026-12-05T13:42:00.000Z',
  ]);
});

it('stops tracking when sharing was paused on the server', async () => {
  signIn();
  jest.spyOn(locationApi, 'upload').mockRejectedValue(
    Object.assign(new Error('409'), {
      isAxiosError: true,
      response: { status: 409, data: {} },
    }),
  );

  await handleNativeLocation(at(30));

  expect(native.stopLocationTracking).toHaveBeenCalled();
  expect(queryClient.getQueryData(queryKeys.sharing)).toMatchObject({
    paused: true,
  });
});

it('stops tracking when nobody is signed in', async () => {
  useAuthStore.setState({ status: 'signedOut', session: null, userId: null });
  const upload = jest.spyOn(locationApi, 'upload');

  await handleNativeLocation(at(60));

  expect(upload).not.toHaveBeenCalled();
  expect(native.stopLocationTracking).toHaveBeenCalled();
});

const networkError = () =>
  Object.assign(new Error('Network Error'), { isAxiosError: true });

it('keeps a reading that failed to upload and sends it with the next', async () => {
  signIn();
  const recorded: string[] = [];
  const upload = jest
    .spyOn(locationApi, 'upload')
    .mockRejectedValueOnce(networkError())
    .mockImplementation(async body => {
      recorded.push(body.recordedAt);
    });

  await handleNativeLocation(at(200)); // offline: kept
  await handleNativeLocation(at(201, 100)); // online again: both, in order

  expect(upload).toHaveBeenCalledTimes(3);
  expect(recorded).toEqual([
    '2026-12-05T15:20:00.000Z',
    '2026-12-05T15:21:00.000Z',
  ]);
});

it('does not wait behind an upload that never finishes', async () => {
  signIn();
  const recorded: string[] = [];
  jest
    .spyOn(locationApi, 'upload')
    .mockImplementationOnce(() => new Promise<void>(() => undefined))
    .mockImplementation(async body => {
      recorded.push(body.recordedAt);
    });
  const now = jest.spyOn(Date, 'now').mockReturnValue(1_000_000);

  void handleNativeLocation(at(300)); // hangs
  await new Promise<void>(resolve => setImmediate(() => resolve())); // upload started
  now.mockReturnValue(1_000_000 + 3 * 60 * 1000);
  await handleNativeLocation(at(301, 100));

  expect(recorded).toEqual([
    '2026-12-05T17:00:00.000Z',
    '2026-12-05T17:01:00.000Z',
  ]);
});
