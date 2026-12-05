import { useQuery } from '@tanstack/react-query';
import { familyApi, locationApi, placeApi } from '../api/endpoints';
import { queryKeys } from '../queryClient';
import { useAuthStore } from '../auth/session';
import { dayIntervals, dayKey } from '../utils/day';

/** How often the map polls as a fallback to realtime updates. */
const LATEST_REFRESH_MS = 30_000;

export function useFamilies() {
  const signedIn = useAuthStore(state => state.status === 'signedIn');
  return useQuery({
    queryKey: queryKeys.families,
    queryFn: familyApi.list,
    enabled: signedIn,
  });
}

/** The MVP UI supports one family: the first one the user belongs to. */
export function useCurrentFamily() {
  const query = useFamilies();
  return { ...query, family: query.data?.[0] };
}

export function useLatestLocations(familyId: string | undefined) {
  return useQuery({
    queryKey: queryKeys.latest(familyId ?? ''),
    queryFn: () => locationApi.latest(familyId!),
    enabled: !!familyId,
    refetchInterval: LATEST_REFRESH_MS,
  });
}

/** A member's locations on one local calendar day, oldest first. */
export function useLocationHistory(
  familyId: string | undefined,
  userId: string,
  day: Date,
) {
  return useQuery({
    queryKey: queryKeys.history(familyId ?? '', userId, dayKey(day)),
    queryFn: async () => {
      const parts = await Promise.all(
        dayIntervals(day).map(({ from, until }) =>
          locationApi.history(familyId!, userId, from, until),
        ),
      );
      return parts.flat();
    },
    enabled: !!familyId,
  });
}

export function usePlaces(familyId: string | undefined) {
  return useQuery({
    queryKey: queryKeys.places(familyId ?? ''),
    queryFn: () => placeApi.list(familyId!),
    enabled: !!familyId,
  });
}

export function useLocationSharing() {
  const signedIn = useAuthStore(state => state.status === 'signedIn');
  return useQuery({
    queryKey: queryKeys.sharing,
    queryFn: locationApi.getSharing,
    enabled: signedIn,
  });
}
