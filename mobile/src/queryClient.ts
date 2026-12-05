import { QueryClient } from '@tanstack/react-query';
import { isHttpStatus } from './utils/errors';

export const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      // The API client already retries transient failures.
      retry: (failureCount, error) =>
        failureCount < 1 &&
        !isHttpStatus(error, 404) &&
        !isHttpStatus(error, 401),
      staleTime: 10_000,
    },
  },
});

export const queryKeys = {
  families: ['families'] as const,
  latest: (familyId: string) => ['location', 'latest', familyId] as const,
  /** Without a day: all of the member's cached days (for invalidation). */
  history: (familyId: string, userId: string, day?: string) =>
    day
      ? (['location', 'history', familyId, userId, day] as const)
      : (['location', 'history', familyId, userId] as const),
  sharing: ['location', 'sharing'] as const,
  places: (familyId: string) => ['places', familyId] as const,
};
