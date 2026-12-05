import type {
  FillLayerStyle,
  LineLayerStyle,
} from '@maplibre/maplibre-react-native';
import { colors } from '../components/theme';

/** Map layer paint styles, shared by the map screens. */
export const placeFill: FillLayerStyle = {
  fillColor: colors.primary,
  fillOpacity: 0.15,
};
export const placeFillSelected: FillLayerStyle = {
  fillColor: colors.primary,
  fillOpacity: 0.2,
};
export const placeOutline: LineLayerStyle = {
  lineColor: colors.primary,
  lineWidth: 2,
};
export const trackLineStyle: LineLayerStyle = {
  lineColor: colors.primary,
  lineWidth: 4,
  lineJoin: 'round',
};
