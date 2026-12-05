import type { FamilyMember } from '../api/types';

/** "just now", "5 min ago", "3 h ago", "2 d ago". */
export function formatRelativeTime(
  isoTime: string,
  now: Date = new Date(),
): string {
  const elapsedMs = now.getTime() - Date.parse(isoTime);
  if (Number.isNaN(elapsedMs)) {
    return 'unknown';
  }

  const minutes = Math.floor(elapsedMs / 60_000);
  if (minutes < 1) {
    return 'just now';
  }
  if (minutes < 60) {
    return `${minutes} min ago`;
  }

  const hours = Math.floor(minutes / 60);
  if (hours < 24) {
    return `${hours} h ago`;
  }

  return `${Math.floor(hours / 24)} d ago`;
}

export function formatTime(isoTime: string): string {
  return new Date(isoTime).toLocaleTimeString([], {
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
    return 'Family member';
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
