import { getLanguage, getStrings } from '../i18n';

/** The API serves history in intervals of at most 24 hours. */
const MAX_INTERVAL_MS = 24 * 60 * 60 * 1000;

/** Local midnight at the start of the date's day. */
export function startOfDay(date: Date): Date {
  return new Date(date.getFullYear(), date.getMonth(), date.getDate());
}

/** Calendar arithmetic: still local midnight across daylight saving changes. */
export function addDays(day: Date, days: number): Date {
  return new Date(day.getFullYear(), day.getMonth(), day.getDate() + days);
}

export function isSameDay(a: Date, b: Date): boolean {
  return (
    a.getFullYear() === b.getFullYear() &&
    a.getMonth() === b.getMonth() &&
    a.getDate() === b.getDate()
  );
}

/** "2026-12-05": a stable key for caches and React keys. */
export function dayKey(day: Date): string {
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${day.getFullYear()}-${pad(day.getMonth() + 1)}-${pad(
    day.getDate(),
  )}`;
}

/**
 * Splits [from, until) into consecutive intervals of at most 24 hours. A day
 * when the clocks go back lasts 25 hours and needs two requests.
 */
export function splitInterval(
  from: Date,
  until: Date,
): Array<{ from: Date; until: Date }> {
  const parts: Array<{ from: Date; until: Date }> = [];
  for (let start = from.getTime(); start < until.getTime(); ) {
    const end = Math.min(start + MAX_INTERVAL_MS, until.getTime());
    parts.push({ from: new Date(start), until: new Date(end) });
    start = end;
  }
  return parts;
}

/** The intervals that cover the whole local day. */
export function dayIntervals(day: Date) {
  return splitInterval(startOfDay(day), addDays(startOfDay(day), 1));
}

/** "Today", "Yesterday", or "Wed, Dec 3" (with the year if not this year). */
export function formatDay(day: Date, now: Date = new Date()): string {
  const t = getStrings().day;
  if (isSameDay(day, now)) {
    return t.today;
  }
  if (isSameDay(day, addDays(startOfDay(now), -1))) {
    return t.yesterday;
  }
  return day.toLocaleDateString(getLanguage(), {
    weekday: 'short',
    day: 'numeric',
    month: 'short',
    ...(day.getFullYear() !== now.getFullYear() && { year: 'numeric' }),
  });
}

/** "December 2026", capitalized ("Декабрь 2026 г."). */
export function formatMonth(month: Date): string {
  const text = month.toLocaleDateString(getLanguage(), {
    month: 'long',
    year: 'numeric',
  });
  return text.charAt(0).toUpperCase() + text.slice(1);
}

/** Russian weeks start on Monday, English (US) on Sunday. */
export function firstWeekday(): number {
  return getLanguage() === 'ru' ? 1 : 0;
}

/** Short weekday names in calendar column order. */
export function weekdayNames(): string[] {
  // 2023-01-01 was a Sunday.
  return Array.from({ length: 7 }, (_, i) =>
    new Date(2023, 0, 1 + ((i + firstWeekday()) % 7)).toLocaleDateString(
      getLanguage(),
      { weekday: 'short' },
    ),
  );
}

/**
 * The days of a month as calendar rows of 7, padded with null before the first
 * and after the last day.
 */
export function monthGrid(month: Date, weekStart: number): (Date | null)[][] {
  const year = month.getFullYear();
  const index = month.getMonth();
  const lead = (new Date(year, index, 1).getDay() - weekStart + 7) % 7;
  const length = new Date(year, index + 1, 0).getDate();
  const cells: (Date | null)[] = [
    ...Array<null>(lead).fill(null),
    ...Array.from({ length }, (_, i) => new Date(year, index, i + 1)),
  ];
  while (cells.length % 7 !== 0) {
    cells.push(null);
  }
  const rows: (Date | null)[][] = [];
  for (let i = 0; i < cells.length; i += 7) {
    rows.push(cells.slice(i, i + 7));
  }
  return rows;
}
