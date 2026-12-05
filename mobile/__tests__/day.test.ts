import { useSettingsStore } from '../src/settings/settingsStore';
import {
  addDays,
  dayKey,
  formatDay,
  monthGrid,
  splitInterval,
  weekdayNames,
} from '../src/utils/day';

afterEach(() => useSettingsStore.setState({ language: 'en' }));

it('splits intervals longer than 24 hours', () => {
  const from = new Date('2026-10-25T00:00:00Z');
  // A 25-hour day, as when the clocks go back.
  const parts = splitInterval(from, new Date('2026-10-26T01:00:00Z'));
  expect(parts.map(p => [p.from.toISOString(), p.until.toISOString()])).toEqual(
    [
      ['2026-10-25T00:00:00.000Z', '2026-10-26T00:00:00.000Z'],
      ['2026-10-26T00:00:00.000Z', '2026-10-26T01:00:00.000Z'],
    ],
  );
  expect(splitInterval(from, addDays(from, 0))).toEqual([]);
});

it('names today, yesterday and other days', () => {
  const now = new Date(2026, 11, 5, 15, 30);
  expect(formatDay(new Date(2026, 11, 5), now)).toBe('Today');
  expect(formatDay(new Date(2026, 11, 4), now)).toBe('Yesterday');
  expect(formatDay(new Date(2026, 11, 1), now)).toMatch(/Dec/);
  expect(formatDay(new Date(2025, 11, 1), now)).toMatch(/2025/);
  useSettingsStore.setState({ language: 'ru' });
  expect(formatDay(new Date(2026, 11, 4), now)).toBe('Вчера');
});

it('lays out a month starting on the language week start', () => {
  // December 2026 starts on a Tuesday and has 31 days.
  const sundayFirst = monthGrid(new Date(2026, 11, 1), 0);
  expect(sundayFirst[0].slice(0, 3)).toEqual([
    null,
    null,
    new Date(2026, 11, 1),
  ]);
  expect(sundayFirst.flat().filter(Boolean)).toHaveLength(31);
  expect(sundayFirst.every(row => row.length === 7)).toBe(true);

  const mondayFirst = monthGrid(new Date(2026, 11, 1), 1);
  expect(mondayFirst[0][1]).toEqual(new Date(2026, 11, 1));
  expect(dayKey(new Date(2026, 0, 9))).toBe('2026-01-09');

  expect(weekdayNames()[0]).toMatch(/^Sun/);
  useSettingsStore.setState({ language: 'ru' });
  expect(weekdayNames()[0]).toMatch(/^пн/i);
});
