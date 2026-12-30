import { AppState } from 'react-native';

import { QueryClient, focusManager } from '@tanstack/react-query';
import { isAxiosError } from 'axios';

import { AppConstants } from '@constants/appConstants';

// Coming back to the foreground counts as "focus": stale queries on the visible screen refetch.
focusManager.setEventListener((handleFocus) => {
  const sub = AppState.addEventListener('change', (state) =>
    handleFocus(state === AppConstants.QUERY.APP_STATE_ACTIVE),
  );
  return () => sub.remove();
});

// Only no-response (network) and 5xx failures are worth retrying; a 4xx fails the same way again.
const isRetryable = (error: unknown): boolean =>
  isAxiosError(error) &&
  (!error.response || error.response.status >= AppConstants.HTTP.SERVER_ERROR);

export const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      retry: (failureCount, error) =>
        failureCount < AppConstants.QUERY.MAX_RETRIES && isRetryable(error),
      staleTime: AppConstants.QUERY.STALE_TIME_MS,
    },
  },
});

/**
 * Called after every successful write. A write can move balances, stock and reports across
 * domains, so everything is marked stale. Only queries on the focused screen refetch now
 * (hooks pass `subscribed: isFocused`); the rest refetch when their screen is next focused.
 */
// ponytail: invalidates every query on any write; scope by URL prefix if refetch volume matters.
export const invalidateAfterWrite = (url: string | undefined): void => {
  if (url && AppConstants.QUERY.NO_INVALIDATE_PATHS.some((p) => url.startsWith(p))) return;
  void queryClient.invalidateQueries();
};
