import { MAX_RETRIES, retryDelayMs, shouldRetry } from '../src/api/retryPolicy';

describe('shouldRetry', () => {
  it('retries idempotent requests on network errors and transient statuses', () => {
    expect(shouldRetry({ method: 'get', attempt: 0 })).toBe(true);
    for (const status of [408, 429, 502, 503, 504]) {
      expect(shouldRetry({ method: 'put', status, attempt: 0 })).toBe(true);
    }
  });

  it('does not retry client errors or 500', () => {
    for (const status of [400, 401, 404, 409, 500]) {
      expect(shouldRetry({ method: 'get', status, attempt: 0 })).toBe(false);
    }
  });

  it('retries POST only when the request opts in', () => {
    expect(shouldRetry({ method: 'post', attempt: 0 })).toBe(false);
    expect(
      shouldRetry({ method: 'post', attempt: 0, retryNonIdempotent: true }),
    ).toBe(true);
  });

  it('stops after the maximum attempts and for cancelled requests', () => {
    expect(shouldRetry({ method: 'get', attempt: MAX_RETRIES })).toBe(false);
    expect(shouldRetry({ method: 'get', attempt: 0, cancelled: true })).toBe(
      false,
    );
  });
});

describe('retryDelayMs', () => {
  it('backs off exponentially with a cap', () => {
    expect([0, 1, 2, 3, 10].map(retryDelayMs)).toEqual([
      500, 1000, 2000, 4000, 5000,
    ]);
  });
});
