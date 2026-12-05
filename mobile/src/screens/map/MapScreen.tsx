import {
  Camera,
  type CameraRef,
  GeoJSONSource,
  Layer,
  Map as MapLibreMap,
  Marker,
  NativeUserLocation,
} from '@maplibre/maplibre-react-native';
import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import React, { useEffect, useMemo, useRef, useState } from 'react';
import { Pressable, StyleSheet, Text, View } from 'react-native';
import { useAuthStore } from '../../auth/session';
import { Avatar } from '../../components/Avatar';
import { ErrorView, LoadingView } from '../../components/Screen';
import { colors, spacing } from '../../components/theme';
import {
  useCurrentFamily,
  useLatestLocations,
  usePlaces,
} from '../../family/queries';
import { boundsOf, circlesCollection, toLngLat } from '../../map/geo';
import { placeFill, placeOutline } from '../../map/layerStyles';
import { MAP_STYLE_URL } from '../../map/mapStyle';
import type { MapStackParamList } from '../../navigation/types';
import { describeError } from '../../utils/errors';
import { useStrings } from '../../i18n';
import { formatRelativeTime, memberName } from '../../utils/format';

type Props = NativeStackScreenProps<MapStackParamList, 'MapHome'>;

const PADDING = { top: 80, right: 60, bottom: 80, left: 60 };

export function MapScreen({ navigation }: Props) {
  const { family } = useCurrentFamily();
  const latest = useLatestLocations(family?.id);

  if (latest.isPending && !!family) {
    return <LoadingView />;
  }
  if (latest.isError && !latest.data) {
    return (
      <ErrorView
        message={describeError(latest.error)}
        onRetry={() => void latest.refetch()}
      />
    );
  }

  // Mount the map only once locations are known, so its first camera
  // position can frame the family.
  return <FamilyMap navigation={navigation} />;
}

function FamilyMap({ navigation }: Pick<Props, 'navigation'>) {
  const t = useStrings();
  const { family } = useCurrentFamily();
  const userId = useAuthStore(state => state.userId);
  const latest = useLatestLocations(family?.id);
  const places = usePlaces(family?.id);
  const cameraRef = useRef<CameraRef>(null);
  const [follow, setFollow] = useState(false);

  const membersById = useMemo(
    () => new Map(family?.members.map(member => [member.userId, member]) ?? []),
    [family],
  );
  const pausedNames = family?.members
    .filter(member => member.isSharingPaused && member.userId !== userId)
    .map(member => memberName(member));
  const placeShapes = useMemo(
    () => circlesCollection(places.data ?? []),
    [places.data],
  );

  // Frame everyone once: at mount when locations are known, otherwise
  // when the first locations arrive (e.g. a family with no readings yet).
  const [initialBounds] = useState(() => boundsOf(latest.data ?? []));
  const fitted = useRef(initialBounds !== null);
  useEffect(() => {
    const bounds = boundsOf(latest.data ?? []);
    if (fitted.current || !bounds) {
      return;
    }
    fitted.current = true;
    cameraRef.current?.fitBounds(bounds, { padding: PADDING, duration: 0 });
  }, [latest.data]);

  return (
    <View style={styles.flex}>
      <MapLibreMap
        style={styles.flex}
        mapStyle={MAP_STYLE_URL}
        attribution
        logo={false}
      >
        <Camera
          ref={cameraRef}
          initialViewState={
            initialBounds
              ? { bounds: initialBounds, padding: PADDING }
              : { zoom: 1 }
          }
          trackUserLocation={follow ? 'default' : undefined}
          // Panning the map ends tracking; keep the button in sync.
          onTrackUserLocationChange={event =>
            setFollow(event.nativeEvent.trackUserLocation !== null)
          }
        />
        <NativeUserLocation />

        <GeoJSONSource id="places" data={placeShapes}>
          <Layer type="fill" id="places-fill" {...placeFill} />
          <Layer type="line" id="places-outline" {...placeOutline} />
        </GeoJSONSource>

        {latest.data?.map(location => {
          const isMe = location.userId === userId;
          const name = memberName(membersById.get(location.userId));
          return (
            <Marker
              key={location.userId}
              id={location.userId}
              lngLat={toLngLat(location)}
              anchor="bottom"
              onPress={() =>
                navigation.navigate('MemberDetails', {
                  userId: location.userId,
                })
              }
            >
              <View
                style={styles.marker}
                accessibilityRole="button"
                accessibilityLabel={t.map.markerLabel(
                  isMe ? t.common.you : name,
                  formatRelativeTime(location.recordedAt),
                  location.batteryLevel,
                )}
              >
                <Avatar name={name} size={isMe ? 36 : 44} />
                <Text style={styles.markerLabel}>
                  {isMe ? t.common.you : name} ·{' '}
                  {formatRelativeTime(location.recordedAt)}
                </Text>
              </View>
            </Marker>
          );
        })}
      </MapLibreMap>

      {!!pausedNames?.length && (
        <View style={styles.banner}>
          <Text style={styles.bannerText}>
            {t.map.pausedSharing(pausedNames)}
          </Text>
        </View>
      )}

      <Pressable
        accessibilityRole="switch"
        accessibilityState={{ checked: follow }}
        accessibilityLabel={t.map.followLabel}
        onPress={() => setFollow(value => !value)}
        style={[styles.followButton, follow && styles.followActive]}
      >
        <Text style={[styles.followText, follow && styles.followTextActive]}>
          {follow ? t.map.following : t.map.followMe}
        </Text>
      </Pressable>
    </View>
  );
}

const shadow = {
  shadowColor: '#000',
  shadowOpacity: 0.2,
  shadowRadius: 4,
  shadowOffset: { width: 0, height: 2 },
};

const styles = StyleSheet.create({
  flex: { flex: 1 },
  marker: { alignItems: 'center' },
  markerLabel: {
    marginTop: 2,
    paddingHorizontal: spacing.xs + 2,
    paddingVertical: 1,
    borderRadius: 4,
    overflow: 'hidden',
    backgroundColor: colors.surface,
    color: colors.text,
    fontSize: 12,
  },
  banner: {
    position: 'absolute',
    top: spacing.md,
    left: spacing.md,
    right: spacing.md,
    backgroundColor: colors.surface,
    borderRadius: 8,
    padding: spacing.sm,
    elevation: 2,
    ...shadow,
  },
  bannerText: { color: colors.warning, textAlign: 'center' },
  followButton: {
    position: 'absolute',
    right: spacing.md,
    bottom: spacing.lg,
    backgroundColor: colors.surface,
    borderRadius: 24,
    paddingHorizontal: spacing.md,
    paddingVertical: spacing.sm + 2,
    elevation: 3,
    ...shadow,
  },
  followActive: { backgroundColor: colors.primary },
  followText: { color: colors.primary, fontWeight: '600' },
  followTextActive: { color: colors.primaryText },
});
