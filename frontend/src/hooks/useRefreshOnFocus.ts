import { useCallback, useRef } from 'react';

import { useFocusEffect, useIsFocused } from '@react-navigation/native';
import { QueryKey, useQueryClient } from '@tanstack/react-query';

/**
 * Every time the screen comes into focus, the cached data under `keys` (prefix match) is dropped,
 * so the skeleton shows and fresh data is fetched — only page 1 for infinite lists. Keys with
 * nothing cached are skipped, since their first load is already running.
 * Returns `isFocused` for the queries' `subscribed` option.
 */
export const useRefreshOnFocus = (...keys: QueryKey[]): boolean => {
  const queryClient = useQueryClient();
  const keysRef = useRef(keys);
  keysRef.current = keys;

  useFocusEffect(
    useCallback(() => {
      keysRef.current.forEach((queryKey) => {
        const cached = queryClient
          .getQueriesData({ queryKey })
          .some(([, data]) => data !== undefined);
        if (cached) void queryClient.resetQueries({ queryKey });
      });
    }, [queryClient]),
  );

  return useIsFocused();
};
