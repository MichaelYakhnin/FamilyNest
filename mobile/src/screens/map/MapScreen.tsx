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
import { useIsFocused } from '@react-navigation/native';
import {
  AppState,
  Pressable,
  ScrollView,
  StyleSheet,
  Text,
  View,
} from 'react-native';
import { useAuthStore } from '../../auth/session';
import { Avatar } from '../../components/Avatar';
import { ErrorView, LoadingView } from '../../components/Screen';
import { colors, spacing } from '../../components/theme';
import {
  useCurrentFamily,
  useLatestLocations,
  usePlaces,
} from '../../family/queries';
import {
  boundsOf,
  circlesCollection,
  groupNearby,
  toLngLat,
} from '../../map/geo';
import { placeFill, placeOutline } from '../../map/layerStyles';
import { MAP_STYLE_URL } from '../../map/mapStyle';
import type { MapStackParamList } from '../../navigation/types';
import { describeError } from '../../utils/errors';
import { useStrings } from '../../i18n';
import { formatRelativeTime, memberName } from '../../utils/format';

type Props = NativeStackScreenProps<MapStackParamList, 'MapHome'>;

const PADDING = { top: 80, right: 60, bottom: 80, left: 60 };

/**
 * Whether the map is on screen. The "you are here" dot asks Android for a
 * location every second; the tracking service keeps the app allowed to get
 * locations in the background, so the dot must go away when it is not seen.
 */
function useMapVisible(): boolean {
  const focused = useIsFocused();
  const [active, setActive] = useState(AppState.currentState === 'active');
  useEffect(() => {
    const subscription = AppState.addEventListener('change', state =>
      setActive(state === 'active'),
    );
    return () => subscription.remove();
  }, []);
  return focused && active;
}
/** Members closer than this share one marker, so none hides another. */
const SAME_SPOT_METERS = 40;
/** The second reload after the map comes on screen. */
const RELOAD_AFTER_OPEN_MS = 5_000;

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
  const visible = useMapVisible();
  const [selectedId, setSelectedId] = useState<string | null>(null);

  const membersById = useMemo(
    () => new Map(family?.members.map(member => [member.userId, member]) ?? []),
    [family],
  );
  const displayName = (id: string) =>
    id === userId ? t.common.you : memberName(membersById.get(id));
  const pausedNames = family?.members
    .filter(member => member.isSharingPaused && member.userId !== userId)
    .map(member => memberName(member));
  const placeShapes = useMemo(
    () => circlesCollection(places.data ?? []),
    [places.data],
  );

  // Me first, then the others by name: the order of the member bar.
  const locations = useMemo(() => {
    const byName = (id: string) => memberName(membersById.get(id));
    return [...(latest.data ?? [])].sort((a, b) =>
      a.userId === userId
        ? -1
        : b.userId === userId
        ? 1
        : byName(a.userId).localeCompare(byName(b.userId)),
    );
  }, [latest.data, membersById, userId]);
  // One marker per spot. Native marker views ignore draw order, so
  // members at the same spot (e.g. everyone at home) share a marker
  // rather than covering each other.
  const groups = useMemo(
    () => groupNearby(locations, SAME_SPOT_METERS),
    [locations],
  );
  const selected = locations.find(item => item.userId === selectedId);

  // Reload when the map comes on screen, and again shortly after: phones
  // that were offline (this one too) send their waiting readings when the
  // app opens, just after the first load.
  const { refetch } = latest;
  useEffect(() => {
    if (!visible) {
      return;
    }
    void refetch();
    const timer = setTimeout(() => void refetch(), RELOAD_AFTER_OPEN_MS);
    return () => clearTimeout(timer);
  }, [visible, refetch]);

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

  const select = (id: string) => {
    const location = locations.find(item => item.userId === id);
    if (!location) {
      return;
    }
    setSelectedId(id);
    setFollow(false);
    cameraRef.current?.flyTo({
      center: toLngLat(location),
      zoom: 15,
      duration: 800,
    });
  };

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
          trackUserLocation={follow && visible ? 'default' : undefined}
          // Panning the map ends tracking; keep the button in sync.
          onTrackUserLocationChange={event =>
            setFollow(event.nativeEvent.trackUserLocation !== null)
          }
        />
        {visible && <NativeUserLocation />}

        <GeoJSONSource id="places" data={placeShapes}>
          <Layer type="fill" id="places-fill" {...placeFill} />
          <Layer type="line" id="places-outline" {...placeOutline} />
        </GeoJSONSource>

        {groups.map(group => {
          const first = group[0];
          const isSelected = group.some(item => item.userId === selectedId);
          const label = group.map(item => displayName(item.userId)).join(', ');
          return (
            <Marker
              key={group.map(item => item.userId).join(',')}
              id={first.userId}
              lngLat={toLngLat(first)}
              anchor="bottom"
              // A shared marker steps through its members on each tap.
              onPress={() => {
                const index = group.findIndex(
                  item => item.userId === selectedId,
                );
                select(group[(index + 1) % group.length].userId);
              }}
            >
              <View
                style={styles.marker}
                accessibilityRole="button"
                accessibilityState={{ selected: isSelected }}
                accessibilityLabel={group
                  .map(item =>
                    t.map.markerLabel(
                      displayName(item.userId),
                      formatRelativeTime(item.recordedAt),
                      item.batteryLevel,
                    ),
                  )
                  .join('; ')}
              >
                <View style={styles.avatars}>
                  {group.map((item, index) => {
                    const ringed = item.userId === selectedId;
                    return (
                      <View
                        key={item.userId}
                        style={[
                          styles.markerRing,
                          index > 0 && styles.overlap,
                          ringed && styles.ringActive,
                        ]}
                      >
                        <Avatar
                          name={memberName(membersById.get(item.userId))}
                          size={item.userId === userId && !ringed ? 36 : 44}
                        />
                      </View>
                    );
                  })}
                </View>
                <Text
                  style={[
                    styles.markerLabel,
                    isSelected && styles.markerLabelActive,
                  ]}
                  numberOfLines={1}
                >
                  {group.length > 1
                    ? label
                    : `${label} · ${formatRelativeTime(first.recordedAt)}`}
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

      <View style={styles.bottom} pointerEvents="box-none">
        <Pressable
          accessibilityRole="switch"
          accessibilityState={{ checked: follow }}
          accessibilityLabel={t.map.followLabel}
          onPress={() => {
            setSelectedId(null);
            setFollow(value => !value);
          }}
          style={[styles.followButton, follow && styles.followActive]}
        >
          <Text style={[styles.followText, follow && styles.followTextActive]}>
            {follow ? t.map.following : t.map.followMe}
          </Text>
        </Pressable>

        {selected && (
          <View style={styles.card}>
            <Avatar
              name={memberName(membersById.get(selected.userId))}
              size={44}
            />
            <View style={styles.flex}>
              <Text style={styles.cardName} numberOfLines={1}>
                {displayName(selected.userId)}
              </Text>
              <Text style={styles.cardDetail}>
                {formatRelativeTime(selected.recordedAt)} ·{' '}
                {t.member.battery(selected.batteryLevel)}
              </Text>
            </View>
            <Pressable
              accessibilityRole="button"
              onPress={() =>
                navigation.navigate('MemberDetails', {
                  userId: selected.userId,
                })
              }
              style={styles.cardButton}
            >
              <Text style={styles.cardButtonText}>{t.member.timeline}</Text>
            </Pressable>
            <Pressable
              accessibilityRole="button"
              accessibilityLabel={t.map.closeSelection}
              hitSlop={8}
              onPress={() => setSelectedId(null)}
            >
              <Text style={styles.close}>✕</Text>
            </Pressable>
          </View>
        )}

        {locations.length > 1 && (
          <ScrollView
            horizontal
            showsHorizontalScrollIndicator={false}
            contentContainerStyle={styles.chips}
          >
            {locations.map(location => {
              const isSelected = location.userId === selectedId;
              return (
                <Pressable
                  key={location.userId}
                  accessibilityRole="button"
                  accessibilityState={{ selected: isSelected }}
                  onPress={() => select(location.userId)}
                  style={[styles.chip, isSelected && styles.chipActive]}
                >
                  <Avatar
                    name={memberName(membersById.get(location.userId))}
                    size={24}
                  />
                  <Text
                    style={[
                      styles.chipText,
                      isSelected && styles.chipTextActive,
                    ]}
                    numberOfLines={1}
                  >
                    {displayName(location.userId)}
                  </Text>
                </Pressable>
              );
            })}
          </ScrollView>
        )}
      </View>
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
  avatars: { flexDirection: 'row', alignItems: 'flex-end' },
  markerRing: {
    borderRadius: 26,
    borderWidth: 3,
    borderColor: 'transparent',
  },
  overlap: { marginLeft: -14 },
  ringActive: { borderColor: colors.primary },
  markerLabel: {
    marginTop: 2,
    paddingHorizontal: spacing.xs + 2,
    paddingVertical: 1,
    borderRadius: 4,
    overflow: 'hidden',
    backgroundColor: colors.surface,
    color: colors.text,
    fontSize: 12,
    maxWidth: 220,
  },
  markerLabelActive: { fontWeight: '700', color: colors.primary },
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
  bottom: {
    position: 'absolute',
    left: 0,
    right: 0,
    bottom: spacing.md,
    gap: spacing.sm,
  },
  followButton: {
    alignSelf: 'flex-end',
    marginRight: spacing.md,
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
  card: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: spacing.sm,
    marginHorizontal: spacing.md,
    padding: spacing.sm,
    backgroundColor: colors.surface,
    borderRadius: 12,
    elevation: 3,
    ...shadow,
  },
  cardName: { fontSize: 16, fontWeight: '700', color: colors.text },
  cardDetail: { color: colors.muted, fontSize: 13 },
  cardButton: {
    backgroundColor: colors.primary,
    borderRadius: 16,
    paddingHorizontal: spacing.md,
    paddingVertical: spacing.xs + 2,
  },
  cardButtonText: { color: colors.primaryText, fontWeight: '600' },
  close: { color: colors.muted, fontSize: 18, paddingHorizontal: spacing.xs },
  chips: { gap: spacing.sm, paddingHorizontal: spacing.md },
  chip: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: spacing.xs + 2,
    maxWidth: 180,
    backgroundColor: colors.surface,
    borderRadius: 20,
    paddingLeft: spacing.xs,
    paddingRight: spacing.sm + 2,
    paddingVertical: spacing.xs,
    borderWidth: 2,
    borderColor: 'transparent',
    elevation: 2,
    ...shadow,
  },
  chipActive: { borderColor: colors.primary },
  chipText: { color: colors.text, fontWeight: '600', flexShrink: 1 },
  chipTextActive: { color: colors.primary },
});
