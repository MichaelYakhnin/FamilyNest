const BASE64_ALPHABET =
  'ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_';

/** Decodes base64url to a UTF-8 string (no dependency on a global atob). */
function decodeBase64Url(input: string): string {
  const bytes: number[] = [];
  let buffer = 0;
  let bits = 0;
  for (const char of input.replace(/[=]+$/, '')) {
    const value = BASE64_ALPHABET.indexOf(char);
    if (value === -1) {
      throw new Error('Invalid base64url input.');
    }
    buffer = buffer * 64 + value;
    bits += 6;
    if (bits >= 8) {
      bits -= 8;
      const divisor = 2 ** bits;
      bytes.push(Math.floor(buffer / divisor));
      buffer %= divisor;
    }
  }
  return decodeURIComponent(
    bytes.map(byte => `%${byte.toString(16).padStart(2, '0')}`).join(''),
  );
}

/** Reads the subject (user id) claim from a JWT without verifying it. */
export function getJwtSubject(token: string): string | null {
  const payload = token.split('.')[1];
  if (!payload) {
    return null;
  }

  try {
    const claims = JSON.parse(decodeBase64Url(payload)) as { sub?: unknown };
    return typeof claims.sub === 'string' ? claims.sub : null;
  } catch {
    return null;
  }
}
