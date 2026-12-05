import { Platform } from 'react-native';

/** Default API address for a local development stack (Nginx on port 3000). */
export const DEFAULT_SERVER_URL =
  Platform.OS === 'android' ? 'http://10.0.2.2:3000' : 'http://localhost:3000';

/**
 * Normalizes a user-entered server URL to `scheme://host[:port][/path]`
 * without a trailing slash. Returns null when the value is not an http(s) URL.
 */
export function normalizeServerUrl(input: string): string | null {
  const value = input.trim().replace(/\/+$/, '');
  const match = /^(https?):\/\/([^/?#\s]+)(\/[^?#\s]*)?$/i.exec(value);
  if (!match) {
    return null;
  }

  const [, scheme, host, path = ''] = match;
  if (host.startsWith(':') || host.endsWith(':')) {
    return null;
  }

  return `${scheme.toLowerCase()}://${host}${path}`;
}
