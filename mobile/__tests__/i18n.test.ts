import { passwordProblems } from '../src/auth/passwordPolicy';
import { en } from '../src/i18n/en';
import { ru } from '../src/i18n/ru';
import { validatePlaceDraft } from '../src/places/placeForm';
import { useSettingsStore } from '../src/settings/settingsStore';
import { formatRelativeTime, memberName } from '../src/utils/format';

const keysOf = (value: object): string[] =>
  Object.entries(value).flatMap(([key, item]) =>
    typeof item === 'object' && item !== null
      ? keysOf(item).map(sub => `${key}.${sub}`)
      : [key],
  );

afterEach(() => useSettingsStore.setState({ language: 'en' }));

it('has a Russian text for every English key', () => {
  expect(keysOf(ru)).toEqual(keysOf(en));
});

it('formats and validates in the chosen language', () => {
  const now = new Date('2026-12-05T12:00:00Z');
  useSettingsStore.setState({ language: 'ru' });

  expect(formatRelativeTime('2026-12-05T11:55:00Z', now)).toBe('5 мин назад');
  expect(formatRelativeTime('2026-12-05T11:59:30Z', now)).toBe('только что');
  expect(memberName({ email: null })).toBe('Член семьи');
  expect(passwordProblems('short')).toContain('заглавную букву');
  expect(
    validatePlaceDraft({ name: ' ', radius: '150', coordinate: null }),
  ).toMatch(/Название/);

  useSettingsStore.setState({ language: 'en' });
  expect(formatRelativeTime('2026-12-05T11:55:00Z', now)).toBe('5 min ago');
});
