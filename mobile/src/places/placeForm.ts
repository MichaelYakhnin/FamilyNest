import type { PlaceInput } from '../api/types';
import { getStrings } from '../i18n';

export const RADIUS_PRESETS = [100, 200, 500];
export const MAX_RADIUS_METERS = 50_000;

export interface PlaceDraft {
  name: string;
  radius: string;
  coordinate: { latitude: number; longitude: number } | null;
}

/** Validates the editor's fields; returns the API payload or an error message. */
export function validatePlaceDraft(draft: PlaceDraft): PlaceInput | string {
  const t = getStrings().placeEditor;
  const name = draft.name.trim();
  if (name.length === 0 || name.length > 100) {
    return t.nameInvalid;
  }

  const radiusMeters = Number(draft.radius.replace(',', '.'));
  if (
    !Number.isFinite(radiusMeters) ||
    radiusMeters <= 0 ||
    radiusMeters > MAX_RADIUS_METERS
  ) {
    return t.radiusInvalid(MAX_RADIUS_METERS);
  }

  if (!draft.coordinate) {
    return t.locationMissing;
  }

  return { name, radiusMeters, ...draft.coordinate };
}
