import type { FamilyMember } from '../api/types';
import { getLanguage, getStrings } from '../i18n';

/** "just now", "5 min ago", "3 h ago", "2 d ago" in the UI language. */
export function formatRelativeTime(
  isoTime: string,
  now: Date = new Date(),
): string {
  const t = getStrings().time;
  const elapsedMs = now.getTime() - Date.parse(isoTime);
  if (Number.isNaN(elapsedMs)) {
    return t.unknown;
  }

  const minutes = Math.floor(elapsedMs / 60_000);
  if (minutes < 1) {
    return t.justNow;
  }
  if (minutes < 60) {
    return t.minutesAgo(minutes);
  }

  const hours = Math.floor(minutes / 60);
  if (hours < 24) {
    return t.hoursAgo(hours);
  }

  return t.daysAgo(Math.floor(hours / 24));
}

export function formatTime(isoTime: string): string {
  return new Date(isoTime).toLocaleTimeString(getLanguage(), {
    hour: '2-digit',
    minute: '2-digit',
  });
}

/** A display name for a member: the local part of their email address. */
export function memberName(
  member: Pick<FamilyMember, 'email'> | undefined,
): string {
  const email = member?.email?.trim();
  if (!email) {
    return getStrings().common.familyMember;
  }
  return email.split('@')[0] || email;
}

/** One or two uppercase initials for an avatar. */
export function initials(name: string): string {
  const parts = name.split(/[\s._-]+/).filter(Boolean);
  const letters =
    parts.length >= 2
      ? parts[0][0] + parts[1][0]
      : (parts[0] ?? '?').slice(0, 2);
  return letters.toUpperCase();
}
