import type { Family, LatestLocation } from '../api/types';

export interface LocationUpdatedEvent extends LatestLocation {
  familyId: string;
}

export interface FamilyMemberEvent {
  familyId: string;
  userId: string;
  occurredAt: string;
}

/**
 * Merges a realtime location into the latest-locations list. Events can
 * arrive out of order, so an older reading never replaces a newer one.
 */
export function applyLocationUpdate(
  current: LatestLocation[] | undefined,
  event: LocationUpdatedEvent,
): LatestLocation[] | undefined {
  if (!current) {
    return current;
  }

  const location: LatestLocation = {
    userId: event.userId,
    latitude: event.latitude,
    longitude: event.longitude,
    accuracy: event.accuracy,
    batteryLevel: event.batteryLevel,
    recordedAt: event.recordedAt,
  };
  const index = current.findIndex(item => item.userId === location.userId);
  if (index === -1) {
    return [...current, location];
  }

  if (Date.parse(current[index].recordedAt) > Date.parse(location.recordedAt)) {
    return current;
  }

  const next = [...current];
  next[index] = location;
  return next;
}

/** Removes a member who paused sharing from the latest-locations list. */
export function removeMemberLocation(
  current: LatestLocation[] | undefined,
  userId: string,
): LatestLocation[] | undefined {
  return current?.filter(item => item.userId !== userId);
}

/** Updates a member's paused flag in the families list. */
export function setMemberPaused(
  families: Family[] | undefined,
  familyId: string,
  userId: string,
  paused: boolean,
): Family[] | undefined {
  if (!families) {
    return families;
  }

  let changed = false;
  const next = families.map(family => {
    if (family.id !== familyId) {
      return family;
    }

    return {
      ...family,
      members: family.members.map(member => {
        if (member.userId !== userId || member.isSharingPaused === paused) {
          return member;
        }
        changed = true;
        return { ...member, isSharingPaused: paused };
      }),
    };
  });

  return changed ? next : families;
}
