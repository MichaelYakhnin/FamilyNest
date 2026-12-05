import {
  Camera,
  GeoJSONSource,
  Layer,
  Map as MapLibreMap,
  Marker,
  NativeUserLocation,
} from '@maplibre/maplibre-react-native';
import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import { useMutation } from '@tanstack/react-query';
import React, { useEffect, useMemo, useState } from 'react';
import {
  Alert,
  Pressable,
  ScrollView,
  StyleSheet,
  Text,
  View,
} from 'react-native';
import { placeApi } from '../../api/endpoints';
import type { LatestLocation, Place } from '../../api/types';
import { useAuthStore } from '../../auth/session';
import { useStrings } from '../../i18n';
import { Button } from '../../components/Button';
import { ErrorText, KeyboardAwareView } from '../../components/Screen';
import { TextField } from '../../components/TextField';
import { colors, spacing } from '../../components/theme';
import {
  useCurrentFamily,
  useLatestLocations,
  usePlaces,
} from '../../family/queries';
import { circlesCollection, toLngLat } from '../../map/geo';
import { placeFillSelected, placeOutline } from '../../map/layerStyles';
import { MAP_STYLE_URL } from '../../map/mapStyle';
import type { PlacesStackParamList } from '../../navigation/types';
import { RADIUS_PRESETS, validatePlaceDraft } from '../../places/placeForm';
import { queryClient, queryKeys } from '../../queryClient';
import { describeError } from '../../utils/errors';

type Props = NativeStackScreenProps<PlacesStackParamList, 'PlaceEditor'>;

const FALLBACK_CENTER = { latitude: 32.0853, longitude: 34.7818 };

function initialCenter(
  place: Place | undefined,
  mine: LatestLocation | undefined,
) {
  if (place) return { latitude: place.latitude, longitude: place.longitude };
  if (mine) return { latitude: mine.latitude, longitude: mine.longitude };
  return FALLBACK_CENTER;
}

export function PlaceEditorScreen({ route, navigation }: Props) {
  const { placeId } = route.params;
  const t = useStrings();
  const { family } = useCurrentFamily();
  const familyId = family?.id ?? '';
  const userId = useAuthStore(state => state.userId);
  const place = usePlaces(familyId).data?.find(item => item.id === placeId);
  const mine = useLatestLocations(familyId).data?.find(
    item => item.userId === userId,
  );

  const [name, setName] = useState(place?.name ?? '');
  const [radius, setRadius] = useState(String(place?.radiusMeters ?? 150));
  const [coordinate, setCoordinate] = useState(
    place ? { latitude: place.latitude, longitude: place.longitude } : null,
  );
  const [error, setError] = useState<string | null>(null);
  const center = useMemo(() => initialCenter(place, mine), [place, mine]);

  useEffect(() => {
    navigation.setOptions({
      title: placeId ? t.nav.editPlace : t.nav.newPlace,
    });
  }, [navigation, placeId, t]);

  const invalidate = () =>
    queryClient.invalidateQueries({ queryKey: queryKeys.places(familyId) });

  const save = useMutation({
    mutationFn: async () => {
      const input = validatePlaceDraft({ name, radius, coordinate });
      if (typeof input === 'string') {
        throw new Error(input);
      }
      return placeId
        ? placeApi.update(placeId, input)
        : placeApi.create(familyId, input);
    },
    onSuccess: async () => {
      await invalidate();
      navigation.goBack();
    },
    onError: err => setError(describeError(err)),
  });

  const remove = useMutation({
    mutationFn: () => placeApi.remove(placeId!),
    onSuccess: async () => {
      await invalidate();
      navigation.goBack();
    },
    onError: err => setError(describeError(err)),
  });

  const confirmDelete = () =>
    Alert.alert(
      t.placeEditor.deleteTitle,
      t.placeEditor.deleteMessage(place?.name),
      [
        { text: t.common.cancel, style: 'cancel' },
        {
          text: t.placeEditor.deleteConfirm,
          style: 'destructive',
          onPress: () => remove.mutate(),
        },
      ],
    );

  const radiusMeters = Number(radius.replace(',', '.'));
  const radiusShape = useMemo(
    () =>
      circlesCollection(
        coordinate && Number.isFinite(radiusMeters) && radiusMeters > 0
          ? [{ id: 'place', radiusMeters, ...coordinate }]
          : [],
      ),
    [coordinate, radiusMeters],
  );

  // The map stays outside the ScrollView: inside it, the ScrollView takes
  // vertical drags and the map cannot be panned.
  return (
    <KeyboardAwareView style={styles.screen}>
      <MapLibreMap
        style={styles.map}
        mapStyle={MAP_STYLE_URL}
        attribution
        logo={false}
        onPress={event => {
          const [longitude, latitude] = event.nativeEvent.lngLat;
          setCoordinate({ latitude, longitude });
        }}
      >
        <Camera initialViewState={{ center: toLngLat(center), zoom: 14 }} />
        <NativeUserLocation />
        <GeoJSONSource id="place-radius" data={radiusShape}>
          <Layer type="fill" id="place-radius-fill" {...placeFillSelected} />
          <Layer type="line" id="place-radius-outline" {...placeOutline} />
        </GeoJSONSource>
        {coordinate && (
          <Marker id="place" lngLat={toLngLat(coordinate)} anchor="center">
            <View
              style={styles.pin}
              accessibilityLabel={t.placeEditor.pinLabel}
            />
          </Marker>
        )}
      </MapLibreMap>
      <Text style={styles.hint}>
        {coordinate ? t.placeEditor.hintMovePin : t.placeEditor.hintPlacePin}
      </Text>

      <ScrollView
        style={styles.formScroll}
        contentContainerStyle={styles.form}
        keyboardShouldPersistTaps="handled"
      >
        <TextField
          label={t.placeEditor.name}
          value={name}
          onChangeText={setName}
          maxLength={100}
        />
        <TextField
          label={t.placeEditor.radius}
          value={radius}
          onChangeText={setRadius}
          keyboardType="numeric"
        />
        <View style={styles.presets}>
          {RADIUS_PRESETS.map(preset => (
            <Pressable
              key={preset}
              accessibilityRole="button"
              onPress={() => setRadius(String(preset))}
              style={[
                styles.preset,
                Number(radius) === preset && styles.presetActive,
              ]}
            >
              <Text
                style={[
                  styles.presetText,
                  Number(radius) === preset && styles.presetTextActive,
                ]}
              >
                {t.placeEditor.meters(preset)}
              </Text>
            </Pressable>
          ))}
        </View>
        <ErrorText message={error} />
        <Button
          title={t.placeEditor.save}
          onPress={() => save.mutate()}
          loading={save.isPending}
        />
        {placeId && (
          <Button
            title={t.placeEditor.delete}
            variant="danger"
            onPress={confirmDelete}
            loading={remove.isPending}
          />
        )}
      </ScrollView>
    </KeyboardAwareView>
  );
}

const styles = StyleSheet.create({
  screen: { flex: 1, backgroundColor: colors.background },
  // Takes the space the form leaves; shrinks when the keyboard opens.
  map: { flex: 1, minHeight: 160 },
  pin: {
    width: 20,
    height: 20,
    borderRadius: 10,
    backgroundColor: colors.primary,
    borderWidth: 3,
    borderColor: colors.surface,
  },
  hint: { color: colors.muted, textAlign: 'center', padding: spacing.sm },
  formScroll: { flexGrow: 0 },
  form: { padding: spacing.md },
  presets: { flexDirection: 'row', gap: spacing.sm, marginBottom: spacing.md },
  preset: {
    borderWidth: 1,
    borderColor: colors.border,
    borderRadius: 16,
    paddingHorizontal: spacing.md,
    paddingVertical: spacing.xs + 2,
    backgroundColor: colors.surface,
  },
  presetActive: {
    backgroundColor: colors.primary,
    borderColor: colors.primary,
  },
  presetText: { color: colors.text },
  presetTextActive: { color: colors.primaryText },
});
