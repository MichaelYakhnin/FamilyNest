import type { PlaceInput } from '../api/types';

export const RADIUS_PRESETS = [100, 200, 500];
export const MAX_RADIUS_METERS = 50_000;

export interface PlaceDraft {
  name: string;
  radius: string;
  coordinate: { latitude: number; longitude: number } | null;
}

/** Validates the editor's fields; returns the API payload or an error message. */
export function validatePlaceDraft(draft: PlaceDraft): PlaceInput | string {
  const name = draft.name.trim();
  if (name.length === 0 || name.length > 100) {
    return 'Name must be between 1 and 100 characters.';
  }

  const radiusMeters = Number(draft.radius.replace(',', '.'));
  if (
    !Number.isFinite(radiusMeters) ||
    radiusMeters <= 0 ||
    radiusMeters > MAX_RADIUS_METERS
  ) {
    return `Radius must be a positive number of meters, up to ${MAX_RADIUS_METERS}.`;
  }

  if (!draft.coordinate) {
    return 'Tap the map to choose the place location.';
  }

  return { name, radiusMeters, ...draft.coordinate };
}
