import { useNavigation } from '@react-navigation/native';
import type {
  NativeStackNavigationProp,
  NativeStackScreenProps,
} from '@react-navigation/native-stack';
import React from 'react';
import { FlatList, Pressable, StyleSheet, Text, View } from 'react-native';
import { Button } from '../../components/Button';
import { ErrorView, LoadingView } from '../../components/Screen';
import { colors, spacing } from '../../components/theme';
import { useCurrentFamily, usePlaces } from '../../family/queries';
import type { PlacesStackParamList } from '../../navigation/types';
import { describeError } from '../../utils/errors';

type Props = NativeStackScreenProps<PlacesStackParamList, 'PlacesList'>;

/** Header button that opens the editor for a new place. */
export function AddPlaceButton() {
  const navigation =
    useNavigation<
      NativeStackNavigationProp<PlacesStackParamList, 'PlacesList'>
    >();
  return (
    <Pressable
      accessibilityRole="button"
      onPress={() => navigation.navigate('PlaceEditor', {})}
      hitSlop={8}
    >
      <Text style={styles.headerAction}>Add</Text>
    </Pressable>
  );
}

export function PlacesScreen({ navigation }: Props) {
  const { family } = useCurrentFamily();
  const places = usePlaces(family?.id);

  if (places.isPending) {
    return <LoadingView />;
  }
  if (places.isError) {
    return (
      <ErrorView
        message={describeError(places.error)}
        onRetry={() => void places.refetch()}
      />
    );
  }

  return (
    <FlatList
      style={styles.list}
      data={places.data}
      keyExtractor={place => place.id}
      refreshing={places.isRefetching}
      onRefresh={() => void places.refetch()}
      ListEmptyComponent={
        <View style={styles.empty}>
          <Text style={styles.emptyText}>
            Add places like home or school to get alerts when family members
            arrive or leave.
          </Text>
          <Button
            title="Add a place"
            onPress={() => navigation.navigate('PlaceEditor', {})}
          />
        </View>
      }
      renderItem={({ item }) => (
        <Pressable
          accessibilityRole="button"
          onPress={() =>
            navigation.navigate('PlaceEditor', { placeId: item.id })
          }
          style={({ pressed }) => [styles.row, pressed && styles.pressed]}
        >
          <Text style={styles.name}>{item.name}</Text>
          <Text style={styles.meta}>
            {Math.round(item.radiusMeters)} m radius
          </Text>
        </Pressable>
      )}
    />
  );
}

const styles = StyleSheet.create({
  list: { flex: 1, backgroundColor: colors.background },
  headerAction: { color: colors.primary, fontSize: 17, fontWeight: '600' },
  row: {
    padding: spacing.md,
    backgroundColor: colors.surface,
    borderBottomWidth: StyleSheet.hairlineWidth,
    borderBottomColor: colors.border,
  },
  pressed: { backgroundColor: colors.background },
  name: { fontSize: 17, color: colors.text, fontWeight: '600' },
  meta: { color: colors.muted, marginTop: 2 },
  empty: { padding: spacing.lg },
  emptyText: {
    color: colors.muted,
    marginBottom: spacing.md,
    textAlign: 'center',
  },
});
