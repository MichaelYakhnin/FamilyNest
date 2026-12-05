import { useQuery } from '@tanstack/react-query';
import { familyApi, locationApi, placeApi } from '../api/endpoints';
import { queryKeys } from '../queryClient';
import { useAuthStore } from '../auth/session';

/** How often the map polls as a fallback to realtime updates. */
const LATEST_REFRESH_MS = 30_000;
const HISTORY_WINDOW_MS = 24 * 60 * 60 * 1000;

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

export function useLocationHistory(
  familyId: string | undefined,
  userId: string,
) {
  return useQuery({
    queryKey: queryKeys.history(familyId ?? '', userId),
    queryFn: () => {
      const until = new Date();
      const from = new Date(until.getTime() - HISTORY_WINDOW_MS);
      return locationApi.history(familyId!, userId, from, until);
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
