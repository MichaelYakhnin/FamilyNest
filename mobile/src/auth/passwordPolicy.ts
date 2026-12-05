import { getStrings } from '../i18n';

/** Mirrors the server's password policy so users get feedback before submitting. */
export function passwordProblems(password: string): string[] {
  const t = getStrings().password;
  const problems: string[] = [];
  if (password.length < 12) problems.push(t.minLength);
  if (!/[a-z]/.test(password)) problems.push(t.lowercase);
  if (!/[A-Z]/.test(password)) problems.push(t.uppercase);
  if (!/\d/.test(password)) problems.push(t.digit);
  if (!/[^a-zA-Z\d]/.test(password)) problems.push(t.symbol);
  return problems;
}
