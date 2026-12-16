import { useGetManagedTeamsQuery } from "../../../store/serviceApi";
import { useGetPracticesQuery } from "../../../store/teamPracticesApi";

type CacheScope = { cacheScope: string };

// These generated GET endpoints ignore their arguments; RTK Query still uses
// the argument to separate private caches without sending it to the server.
export const useScopedPracticesQuery = useGetPracticesQuery as unknown as (
  scope: CacheScope,
  options?: Parameters<typeof useGetPracticesQuery>[1]
) => ReturnType<typeof useGetPracticesQuery>;

export const useScopedManagedTeamsQuery = useGetManagedTeamsQuery as unknown as (
  scope: CacheScope,
  options?: Parameters<typeof useGetManagedTeamsQuery>[1]
) => ReturnType<typeof useGetManagedTeamsQuery>;
