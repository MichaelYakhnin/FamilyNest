import type { Family, LatestLocation } from '../src/api/types';
import {
  applyLocationUpdate,
  removeMemberLocation,
  setMemberPaused,
} from '../src/realtime/cacheUpdates';

const location = (
  userId: string,
  recordedAt: string,
  latitude = 1,
): LatestLocation => ({
  userId,
  latitude,
  longitude: 2,
  accuracy: 5,
  batteryLevel: 80,
  recordedAt,
});

describe('applyLocationUpdate', () => {
  const current = [
    location('a', '2026-12-05T10:00:00Z'),
    location('b', '2026-12-05T10:00:00Z'),
  ];

  it('replaces a member with a newer reading', () => {
    const next = applyLocationUpdate(current, {
      familyId: 'f',
      ...location('a', '2026-12-05T10:01:00Z', 9),
    });
    expect(next).toEqual([
      location('a', '2026-12-05T10:01:00Z', 9),
      current[1],
    ]);
    expect(next?.[0]).not.toHaveProperty('familyId');
  });

  it('ignores readings older than the displayed one', () => {
    const next = applyLocationUpdate(current, {
      familyId: 'f',
      ...location('a', '2026-12-05T09:59:00Z', 9),
    });
    expect(next).toBe(current);
  });

  it('adds members without a location yet', () => {
    const next = applyLocationUpdate(current, {
      familyId: 'f',
      ...location('c', '2026-12-05T10:00:00Z'),
    });
    expect(next).toHaveLength(3);
  });

  it('leaves an unloaded cache alone', () => {
    expect(
      applyLocationUpdate(undefined, {
        familyId: 'f',
        ...location('a', '2026-12-05T10:00:00Z'),
      }),
    ).toBeUndefined();
  });
});

describe('removeMemberLocation', () => {
  it('removes the paused member', () => {
    expect(
      removeMemberLocation([location('a', 'x'), location('b', 'x')], 'a')?.map(
        l => l.userId,
      ),
    ).toEqual(['b']);
  });
});

describe('setMemberPaused', () => {
  const families: Family[] = [
    {
      id: 'f',
      name: 'Nest',
      createdAt: 'x',
      members: [
        {
          userId: 'a',
          email: 'a@example.com',
          joinedAt: 'x',
          isSharingPaused: false,
        },
      ],
    },
  ];

  it('flags the member in the right family', () => {
    expect(
      setMemberPaused(families, 'f', 'a', true)?.[0].members[0].isSharingPaused,
    ).toBe(true);
  });

  it('returns the same reference when nothing changes', () => {
    expect(setMemberPaused(families, 'f', 'a', false)).toBe(families);
    expect(setMemberPaused(families, 'other', 'a', true)).toBe(families);
  });
});
