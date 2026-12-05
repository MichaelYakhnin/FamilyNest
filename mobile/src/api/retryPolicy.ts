export const MAX_RETRIES = 2;

const IDEMPOTENT_METHODS = new Set(['get', 'head', 'options', 'put', 'delete']);
const RETRIABLE_STATUSES = new Set([408, 429, 502, 503, 504]);

export interface RetryCandidate {
  method?: string;
  /** HTTP status; undefined for network errors and timeouts. */
  status?: number;
  /** Retries already made for this request. */
  attempt: number;
  /** Request opted in to retries although its method is not idempotent. */
  retryNonIdempotent?: boolean;
  cancelled?: boolean;
}

/**
 * Retries transient failures (network errors, timeouts, 408/429/502/503/504)
 * of idempotent requests, and of other requests that opted in, up to
 * MAX_RETRIES times.
 */
export function shouldRetry(candidate: RetryCandidate): boolean {
  if (candidate.cancelled || candidate.attempt >= MAX_RETRIES) {
    return false;
  }

  const method = (candidate.method ?? 'get').toLowerCase();
  if (!IDEMPOTENT_METHODS.has(method) && !candidate.retryNonIdempotent) {
    return false;
  }

  return (
    candidate.status === undefined || RETRIABLE_STATUSES.has(candidate.status)
  );
}

/** Exponential backoff: 500 ms, 1 s, 2 s ... capped at 5 s. */
export function retryDelayMs(attempt: number): number {
  return Math.min(5_000, 500 * 2 ** attempt);
}
