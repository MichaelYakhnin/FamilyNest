import { distanceMeters } from '../src/location/uploadPolicy';
import {
  boundsOf,
  circlePolygon,
  groupNearby,
  lineFeature,
  toLngLat,
} from '../src/map/geo';

const home = { latitude: 32.0853, longitude: 34.7818 };

describe('toLngLat', () => {
  it('orders coordinates longitude first, as MapLibre expects', () => {
    expect(toLngLat(home)).toEqual([34.7818, 32.0853]);
  });
});

describe('boundsOf', () => {
  it('returns null without points', () => {
    expect(boundsOf([])).toBeNull();
  });

  it('returns [west, south, east, north] for spread-out points', () => {
    expect(
      boundsOf([
        { latitude: 32, longitude: 34 },
        { latitude: 33, longitude: 35 },
      ]),
    ).toEqual([34, 32, 35, 33]);
  });

  it('widens a single point to about a kilometer', () => {
    const [west, south, east, north] = boundsOf([home])!;
    expect(east - west).toBeCloseTo(0.01, 10);
    expect(north - south).toBeCloseTo(0.01, 10);
    expect((west + east) / 2).toBeCloseTo(home.longitude, 10);
  });
});

describe('circlePolygon', () => {
  it('draws a closed ring whose points lie at the radius', () => {
    const ring = circlePolygon(home, 150, 32).coordinates[0];

    expect(ring).toHaveLength(33);
    expect(ring[0]).toEqual(ring[ring.length - 1]);
    for (const [longitude, latitude] of ring) {
      expect(distanceMeters(home, { latitude, longitude })).toBeCloseTo(150, 1);
    }
  });
});

describe('lineFeature', () => {
  it('builds a GeoJSON line in longitude/latitude order', () => {
    expect(
      lineFeature([home, { latitude: 32.09, longitude: 34.79 }]).geometry,
    ).toEqual({
      type: 'LineString',
      coordinates: [
        [34.7818, 32.0853],
        [34.79, 32.09],
      ],
    });
  });
});

describe('groupNearby', () => {
  const near = { latitude: 32.0854, longitude: 34.7818 }; // ~11 m north
  const far = { latitude: 32.0953, longitude: 34.7818 }; // ~1.1 km north

  it('puts points at the same spot in one group, in input order', () => {
    expect(groupNearby([home, far, near], 30)).toEqual([[home, near], [far]]);
  });

  it('returns no groups without points', () => {
    expect(groupNearby([], 30)).toEqual([]);
  });
});
