import type { Feature, FeatureCollection, LineString, Polygon } from 'geojson';
import { distanceMeters } from '../location/uploadPolicy';

export interface Coordinate {
  latitude: number;
  longitude: number;
}

/** [west, south, east, north], as MapLibre expects. */
export type Bounds = [number, number, number, number];

const EARTH_RADIUS_METERS = 6_371_000;
/** Minimum span so a single point is not shown at maximum zoom (~1 km). */
const MIN_SPAN_DEGREES = 0.01;

export const toLngLat = ({
  latitude,
  longitude,
}: Coordinate): [number, number] => [longitude, latitude];

/** The bounding box of the points, widened to at least MIN_SPAN_DEGREES. */
export function boundsOf(points: Coordinate[]): Bounds | null {
  if (points.length === 0) {
    return null;
  }

  let west = Infinity;
  let south = Infinity;
  let east = -Infinity;
  let north = -Infinity;
  for (const { latitude, longitude } of points) {
    west = Math.min(west, longitude);
    east = Math.max(east, longitude);
    south = Math.min(south, latitude);
    north = Math.max(north, latitude);
  }

  const padLon = Math.max(0, (MIN_SPAN_DEGREES - (east - west)) / 2);
  const padLat = Math.max(0, (MIN_SPAN_DEGREES - (north - south)) / 2);
  return [west - padLon, south - padLat, east + padLon, north + padLat];
}

/**
 * A polygon approximating a circle of the given radius on the Earth's
 * surface, for drawing place geofences.
 */
export function circlePolygon(
  center: Coordinate,
  radiusMeters: number,
  steps = 64,
): Polygon {
  const angular = radiusMeters / EARTH_RADIUS_METERS;
  const lat1 = (center.latitude * Math.PI) / 180;
  const lon1 = (center.longitude * Math.PI) / 180;
  const ring: [number, number][] = [];

  for (let i = 0; i <= steps; i++) {
    const bearing = (2 * Math.PI * (i % steps)) / steps;
    const lat2 = Math.asin(
      Math.sin(lat1) * Math.cos(angular) +
        Math.cos(lat1) * Math.sin(angular) * Math.cos(bearing),
    );
    const lon2 =
      lon1 +
      Math.atan2(
        Math.sin(bearing) * Math.sin(angular) * Math.cos(lat1),
        Math.cos(angular) - Math.sin(lat1) * Math.sin(lat2),
      );
    ring.push([(lon2 * 180) / Math.PI, (lat2 * 180) / Math.PI]);
  }

  return { type: 'Polygon', coordinates: [ring] };
}

export function circlesCollection(
  circles: (Coordinate & { id: string; radiusMeters: number })[],
): FeatureCollection<Polygon> {
  return {
    type: 'FeatureCollection',
    features: circles.map(
      (circle): Feature<Polygon> => ({
        type: 'Feature',
        id: circle.id,
        properties: {},
        geometry: circlePolygon(circle, circle.radiusMeters),
      }),
    ),
  };
}

export function lineFeature(points: Coordinate[]): Feature<LineString> {
  return {
    type: 'Feature',
    properties: {},
    geometry: { type: 'LineString', coordinates: points.map(toLngLat) },
  };
}

/**
 * Groups points that lie within `radiusMeters` of a group's first point,
 * keeping input order, so people at the same spot share one map marker.
 */
export function groupNearby<T extends Coordinate>(
  points: T[],
  radiusMeters: number,
): T[][] {
  const groups: T[][] = [];
  for (const point of points) {
    const group = groups.find(
      items => distanceMeters(items[0], point) <= radiusMeters,
    );
    if (group) {
      group.push(point);
    } else {
      groups.push([point]);
    }
  }
  return groups;
}
