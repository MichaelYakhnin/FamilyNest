import axios from 'axios';
import type { ProblemDetails } from '../api/types';

/** A short, user-facing description of a failed API call. */
export function describeError(
  error: unknown,
  fallback = 'Something went wrong.',
): string {
  if (!axios.isAxiosError(error)) {
    return error instanceof Error && error.message ? error.message : fallback;
  }

  if (!error.response) {
    return 'Cannot reach the server. Check your connection and the server URL in Settings.';
  }

  const problem = error.response.data as ProblemDetails | undefined;
  const fieldErrors = problem?.errors
    ? Object.values(problem.errors).flat()
    : [];
  if (fieldErrors.length > 0) {
    return fieldErrors.join('\n');
  }

  return problem?.detail ?? problem?.title ?? fallback;
}

export const isHttpStatus = (error: unknown, status: number) =>
  axios.isAxiosError(error) && error.response?.status === status;
