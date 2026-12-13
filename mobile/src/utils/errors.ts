import axios from 'axios';
import type { ProblemDetails } from '../api/types';
import { getStrings } from '../i18n';

/** A short, user-facing description of a failed API call. */
export function describeError(
  error: unknown,
  fallback = getStrings().common.somethingWentWrong,
): string {
  if (!axios.isAxiosError(error)) {
    return error instanceof Error && error.message ? error.message : fallback;
  }

  if (!error.response) {
    return getStrings().common.cannotReachServer;
  }

  const problem = error.response.data as ProblemDetails | undefined;
  const fieldErrors = problem?.errors
    ? Object.values(problem.errors).flat()
    : [];
  if (fieldErrors.length > 0) {
    return fieldErrors.join('\n');
  }

  // Server messages (validation, problem details) are in English.
  return problem?.detail ?? problem?.title ?? fallback;
}

export const isHttpStatus = (error: unknown, status: number) =>
  axios.isAxiosError(error) && error.response?.status === status;

/** Whether the server rejected this request field (a validation problem key). */
export const hasFieldError = (error: unknown, field: string) =>
  axios.isAxiosError(error) &&
  Boolean(
    (error.response?.data as ProblemDetails | undefined)?.errors?.[field],
  );
