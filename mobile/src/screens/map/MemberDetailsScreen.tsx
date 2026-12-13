import {
  Camera,
  GeoJSONSource,
  Layer,
  Map as MapLibreMap,
  Marker,
} from '@maplibre/maplibre-react-native';
import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import React, { useEffect, useMemo, useState } from 'react';
import { FlatList, StyleSheet, Text, View } from 'react-native';
import { useAuthStore } from '../../auth/session';
import { Avatar } from '../../components/Avatar';
import { DayPicker } from '../../components/DayPicker';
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
import { dayKey, isSameDay, startOfDay } from '../../utils/day';
import { formatRelativeTime, formatTime, memberName } from '../../utils/format';
import { ResetPasswordLink } from './ResetPasswordLink';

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
  const [day, setDay] = useState(() => startOfDay(new Date()));
  const isToday = isSameDay(day, new Date());
  const history = useLocationHistory(family?.id, userId, day);

  useEffect(() => navigation.setOptions({ title: name }), [navigation, name]);

  // Newest first for the timeline; chronological for the track line.
  const timeline = useMemo(
    () => [...(history.data ?? [])].reverse(),
    [history.data],
  );
  const track = useMemo(() => history.data ?? [], [history.data]);
  const trackLine = useMemo(() => lineFeature(track), [track]);
  const trackBounds = useMemo(() => boundsOf(track), [track]);
  // The profile shows the member's current state, whichever day is chosen.
  const lastPoint = latest ?? (isToday ? timeline[0] : undefined);

  const profile = (
    <View style={styles.profile}>
      <Avatar
        name={memberName(member)}
        size={48}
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
        ) : isToday ? (
          <Text style={styles.detail}>{t.member.noLocation}</Text>
        ) : null}
      </View>
      {userId !== myId && member ? (
        <ResetPasswordLink userId={userId} name={memberName(member)} />
      ) : null}
    </View>
  );

  const map = trackBounds && timeline[0] && (
    // Keyed by day: a new day mounts a new map, fitted to that day's track.
    <MapLibreMap
      key={dayKey(day)}
      style={styles.map}
      mapStyle={MAP_STYLE_URL}
      attribution
      logo={false}
    >
      <Camera initialViewState={{ bounds: trackBounds, padding: PADDING }} />
      <GeoJSONSource id="track" data={trackLine}>
        <Layer type="line" id="track-line" {...trackLineStyle} />
      </GeoJSONSource>
      <Marker id="latest" lngLat={toLngLat(timeline[0])} anchor="center">
        <View
          style={styles.latestDot}
          accessibilityLabel={
            isToday ? t.member.latestLocation : t.member.lastOfDay
          }
        />
      </Marker>
    </MapLibreMap>
  );

  // The map stays outside the list: inside it, the list takes vertical
  // drags and the map cannot be panned. It gets the larger share (3:2).
  return (
    <View style={styles.list}>
      {profile}
      {map}
      <View style={[styles.flex, !!map && styles.timelinePane]}>
        <View style={styles.sectionRow}>
          <Text style={styles.section}>{t.member.timeline}</Text>
          <DayPicker day={day} onChange={setDay} />
        </View>
        {history.isPending ? (
          <LoadingView />
        ) : history.isError ? (
          <ErrorView
            message={describeError(history.error)}
            onRetry={() => void history.refetch()}
          />
        ) : (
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
        )}
      </View>
    </View>
  );
}

const styles = StyleSheet.create({
  flex: { flex: 1 },
  timelinePane: { flex: 2 },
  list: { flex: 1, backgroundColor: colors.background },
  profile: {
    flexDirection: 'row',
    alignItems: 'center',
    paddingHorizontal: spacing.md,
    paddingVertical: spacing.sm,
    gap: spacing.md,
  },
  profileText: { flex: 1 },
  name: { fontSize: 20, fontWeight: '700', color: colors.text },
  detail: { color: colors.muted, marginTop: 2 },
  paused: { color: colors.warning, marginTop: 2 },
  map: {
    flex: 3,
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
  sectionRow: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    paddingLeft: spacing.md,
    paddingTop: spacing.md,
    paddingBottom: spacing.xs,
  },
  section: { fontSize: 16, fontWeight: '600', color: colors.text },
  row: {
    flexDirection: 'row',
    paddingHorizontal: spacing.md,
    paddingVertical: spacing.sm,
    borderBottomWidth: StyleSheet.hairlineWidth,
    borderBottomColor: colors.border,
    backgroundColor: colors.surface,
    gap: spacing.md,
  },
  // A minimum, not a fixed width: "7:03 PM" must fit with large fonts.
  time: { minWidth: 64, color: colors.text, fontWeight: '600' },
  coordinates: { color: colors.text },
  meta: { color: colors.muted, fontSize: 13 },
  empty: { color: colors.muted, padding: spacing.md },
});
