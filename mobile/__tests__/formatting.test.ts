import { getJwtSubject } from '../src/auth/jwt';
import { passwordProblems } from '../src/auth/passwordPolicy';
import { validatePlaceDraft } from '../src/places/placeForm';
import { normalizeServerUrl } from '../src/settings/serverUrl';
import { formatRelativeTime, initials, memberName } from '../src/utils/format';

// base64url of {"sub":"a14b7a24","email":"zoë@example.com"} (contains '_').
const UNICODE_PAYLOAD =
  'eyJzdWIiOiJhMTRiN2EyNCIsImVtYWlsIjoiem_Dq0BleGFtcGxlLmNvbSJ9';
// base64url of {"sub":42}
const NUMERIC_SUB_PAYLOAD = 'eyJzdWIiOjQyfQ';

describe('getJwtSubject', () => {
  it('reads the sub claim, including non-ASCII payloads', () => {
    expect(getJwtSubject(`header.${UNICODE_PAYLOAD}.signature`)).toBe(
      'a14b7a24',
    );
  });

  it('returns null for malformed tokens', () => {
    expect(getJwtSubject('not-a-jwt')).toBeNull();
    expect(getJwtSubject('a.%%%.c')).toBeNull();
    expect(getJwtSubject(`a.${NUMERIC_SUB_PAYLOAD}.c`)).toBeNull();
  });
});

describe('normalizeServerUrl', () => {
  it('accepts http(s) URLs and strips trailing slashes', () => {
    expect(normalizeServerUrl(' HTTPS://api.example.com/ ')).toBe(
      'https://api.example.com',
    );
    expect(normalizeServerUrl('http://10.0.2.2:8080')).toBe(
      'http://10.0.2.2:8080',
    );
    expect(normalizeServerUrl('https://example.com/familynest//')).toBe(
      'https://example.com/familynest',
    );
  });

  it('rejects other values', () => {
    for (const value of [
      '',
      'example.com',
      'ftp://example.com',
      'https://',
      'https://a b',
    ]) {
      expect(normalizeServerUrl(value)).toBeNull();
    }
  });
});

describe('passwordProblems', () => {
  it('matches the server policy', () => {
    expect(passwordProblems('StrongPassword!123')).toEqual([]);
    expect(passwordProblems('short')).toEqual([
      'at least 12 characters',
      'an uppercase letter',
      'a digit',
      'a symbol',
    ]);
  });
});

describe('validatePlaceDraft', () => {
  const coordinate = { latitude: 32.1, longitude: 34.9 };

  it('returns the API payload for a valid draft', () => {
    expect(
      validatePlaceDraft({ name: ' Home ', radius: '150', coordinate }),
    ).toEqual({
      name: 'Home',
      radiusMeters: 150,
      ...coordinate,
    });
  });

  it('reports missing or invalid fields', () => {
    expect(
      validatePlaceDraft({ name: ' ', radius: '150', coordinate }),
    ).toMatch(/Name/);
    expect(
      validatePlaceDraft({ name: 'Home', radius: '0', coordinate }),
    ).toMatch(/Radius/);
    expect(
      validatePlaceDraft({ name: 'Home', radius: 'abc', coordinate }),
    ).toMatch(/Radius/);
    expect(
      validatePlaceDraft({ name: 'Home', radius: '150', coordinate: null }),
    ).toMatch(/map/);
  });
});

describe('formatting helpers', () => {
  const now = new Date('2026-12-05T12:00:00Z');

  it('formats relative times', () => {
    expect(formatRelativeTime('2026-12-05T11:59:30Z', now)).toBe('just now');
    expect(formatRelativeTime('2026-12-05T11:55:00Z', now)).toBe('5 min ago');
    expect(formatRelativeTime('2026-12-05T09:00:00Z', now)).toBe('3 h ago');
    expect(formatRelativeTime('2026-12-03T12:00:00Z', now)).toBe('2 d ago');
    expect(formatRelativeTime('garbage', now)).toBe('unknown');
  });

  it('derives names and initials from email', () => {
    expect(memberName({ email: 'anna.cohen@example.com' })).toBe('anna.cohen');
    expect(memberName({ email: null })).toBe('Family member');
    expect(initials('anna.cohen')).toBe('AC');
    expect(initials('dan')).toBe('DA');
  });
});
