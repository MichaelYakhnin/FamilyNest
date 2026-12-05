import type {
  FillLayerSpecification,
  LineLayerSpecification,
} from '@maplibre/maplibre-react-native';
import { colors } from '../components/theme';

type FillProps = Pick<FillLayerSpecification, 'paint'>;
type LineProps = Pick<LineLayerSpecification, 'paint' | 'layout'>;

/** Map layer paint/layout props, shared by the map screens: `<Layer {...placeFill} />`. */
export const placeFill: FillProps = {
  paint: { 'fill-color': colors.primary, 'fill-opacity': 0.15 },
};
export const placeFillSelected: FillProps = {
  paint: { 'fill-color': colors.primary, 'fill-opacity': 0.2 },
};
export const placeOutline: LineProps = {
  paint: { 'line-color': colors.primary, 'line-width': 2 },
};
export const trackLineStyle: LineProps = {
  paint: { 'line-color': colors.primary, 'line-width': 4 },
  layout: { 'line-join': 'round', 'line-cap': 'round' },
};
