import {
  Camera,
  GeoJSONSource,
  Layer,
  Map as MapLibreMap,
  Marker,
} from '@maplibre/maplibre-react-native';
import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import React, { useEffect, useMemo } from 'react';
import { FlatList, StyleSheet, Text, View } from 'react-native';
import { useAuthStore } from '../../auth/session';
import { Avatar } from '../../components/Avatar';
import { ErrorView, LoadingView } from '../../components/Screen';
import { colors, spacing } from '../../components/theme';
import {
  useCurrentFamily,
  useLatestLocations,
  useLocationHistory,
} from '../../family/queries';
import { boundsOf, lineFeature, toLngLat } from '../../map/geo';
import { trackLineStyle } from '../../map/layerStyles';
import { MAP_STYLE_URL } from '../../map/mapStyle';
import type { MapStackParamList } from '../../navigation/types';
import { describeError } from '../../utils/errors';
import { useStrings } from '../../i18n';
import { formatRelativeTime, formatTime, memberName } from '../../utils/format';

type Props = NativeStackScreenProps<MapStackParamList, 'MemberDetails'>;

const PADDING = { top: 30, right: 30, bottom: 30, left: 30 };

export function MemberDetailsScreen({ route, navigation }: Props) {
  const { userId } = route.params;
  const t = useStrings();
  const { family } = useCurrentFamily();
  const myId = useAuthStore(state => state.userId);
  const member = family?.members.find(item => item.userId === userId);
  const name = userId === myId ? t.common.you : memberName(member);
  const latest = useLatestLocations(family?.id).data?.find(
    item => item.userId === userId,
  );
  const history = useLocationHistory(family?.id, userId);

  useEffect(() => navigation.setOptions({ title: name }), [navigation, name]);

  // Newest first for the timeline; chronological for the track line.
  const timeline = useMemo(
    () => [...(history.data ?? [])].reverse(),
    [history.data],
  );
  const track = useMemo(() => history.data ?? [], [history.data]);
  const trackLine = useMemo(() => lineFeature(track), [track]);
  const trackBounds = useMemo(() => boundsOf(track), [track]);
  const lastPoint = latest ?? timeline[0];

  const header = (
    <View>
      <View style={styles.profile}>
        <Avatar
          name={memberName(member)}
          size={64}
          dimmed={member?.isSharingPaused}
        />
        <View style={styles.profileText}>
          <Text style={styles.name}>{name}</Text>
          {member?.isSharingPaused ? (
            <Text style={styles.paused}>{t.member.sharingPaused}</Text>
          ) : lastPoint ? (
            <>
              <Text style={styles.detail}>
                {t.member.battery(lastPoint.batteryLevel)}
              </Text>
              <Text style={styles.detail}>
                {t.member.lastUpdate(formatRelativeTime(lastPoint.recordedAt))}
              </Text>
            </>
          ) : (
            <Text style={styles.detail}>{t.member.noLocation}</Text>
          )}
        </View>
      </View>

      {trackBounds && timeline[0] && (
        <MapLibreMap
          style={styles.map}
          mapStyle={MAP_STYLE_URL}
          attribution
          logo={false}
        >
          <Camera
            initialViewState={{ bounds: trackBounds, padding: PADDING }}
          />
          <GeoJSONSource id="track" data={trackLine}>
            <Layer type="line" id="track-line" {...trackLineStyle} />
          </GeoJSONSource>
          <Marker id="latest" lngLat={toLngLat(timeline[0])} anchor="center">
            <View
              style={styles.latestDot}
              accessibilityLabel={t.member.latestLocation}
            />
          </Marker>
        </MapLibreMap>
      )}

      <Text style={styles.section}>{t.member.timeline}</Text>
    </View>
  );

  if (history.isPending) {
    return <LoadingView />;
  }
  if (history.isError) {
    return (
      <ErrorView
        message={describeError(history.error)}
        onRetry={() => void history.refetch()}
      />
    );
  }

  // The header (with the map) stays outside the list: inside it, the list
  // takes vertical drags and the map cannot be panned.
  return (
    <View style={styles.list}>
      {header}
      <FlatList
        style={styles.flex}
        data={timeline}
        keyExtractor={(item, index) => `${item.recordedAt}-${index}`}
        ListEmptyComponent={
          <Text style={styles.empty}>{t.member.noHistory}</Text>
        }
        renderItem={({ item }) => (
          <View style={styles.row}>
            <Text style={styles.time}>{formatTime(item.recordedAt)}</Text>
            <View style={styles.flex}>
              <Text style={styles.coordinates}>
                {item.latitude.toFixed(5)}, {item.longitude.toFixed(5)}
              </Text>
              <Text style={styles.meta}>
                {t.member.accuracyAndBattery(
                  Math.round(item.accuracy),
                  item.batteryLevel,
                )}
              </Text>
            </View>
          </View>
        )}
      />
    </View>
  );
}

const styles = StyleSheet.create({
  flex: { flex: 1 },
  list: { flex: 1, backgroundColor: colors.background },
  profile: {
    flexDirection: 'row',
    alignItems: 'center',
    padding: spacing.md,
    gap: spacing.md,
  },
  profileText: { flex: 1 },
  name: { fontSize: 22, fontWeight: '700', color: colors.text },
  detail: { color: colors.muted, marginTop: 2 },
  paused: { color: colors.warning, marginTop: 2 },
  map: {
    height: 200,
    marginHorizontal: spacing.md,
    borderRadius: 8,
    overflow: 'hidden',
  },
  latestDot: {
    width: 16,
    height: 16,
    borderRadius: 8,
    backgroundColor: colors.primary,
    borderWidth: 3,
    borderColor: colors.surface,
  },
  section: {
    fontSize: 16,
    fontWeight: '600',
    color: colors.text,
    paddingHorizontal: spacing.md,
    paddingTop: spacing.lg,
    paddingBottom: spacing.sm,
  },
  row: {
    flexDirection: 'row',
    paddingHorizontal: spacing.md,
    paddingVertical: spacing.sm,
    borderBottomWidth: StyleSheet.hairlineWidth,
    borderBottomColor: colors.border,
    backgroundColor: colors.surface,
    gap: spacing.md,
  },
  time: { width: 56, color: colors.text, fontWeight: '600' },
  coordinates: { color: colors.text },
  meta: { color: colors.muted, fontSize: 13 },
  empty: { color: colors.muted, padding: spacing.md },
});
