import { useCallback, useMemo, useState } from 'react';

import { DrawerActions, useNavigation } from '@react-navigation/native';
import { NativeStackNavigationProp } from '@react-navigation/native-stack';
import { InfiniteData, useInfiniteQuery } from '@tanstack/react-query';

import { CLIENT_FILTER_TYPE_ID_MAP } from '@utils/helpers/clientContent';

import { AppConstants } from '@constants/appConstants';
import { queryKeys } from '@constants/queryKeys';

import { fetchClientsPageAsync } from '../core/clients';
import type { ClientFilter, ClientRow } from '../types/clients.types';
import type { ClientStackParamList } from '../types/navigation.types';
import { useDebouncedValue } from './useDebouncedValue';
import { usePdfDownload } from './usePdfDownload';
import { useRefreshOnFocus } from './useRefreshOnFocus';

export const useClientList = () => {
  const navigation = useNavigation<NativeStackNavigationProp<ClientStackParamList>>();
  const isFocused = useRefreshOnFocus(queryKeys.clients.list());

  const [refreshing, setRefreshing] = useState(false);
  const [search, setSearch] = useState('');
  const [filter, setFilter] = useState<ClientFilter>('all');
  const { downloadPdf, isDownloading: isPdfDownloading } = usePdfDownload();
  const debouncedSearch = useDebouncedValue(
    search.trim(),
    AppConstants.PAGINATION.SEARCH_DEBOUNCE_MS,
  );
  const clientTypeId = CLIENT_FILTER_TYPE_ID_MAP[filter];

  const { data, isLoading, isFetchingNextPage, fetchNextPage, hasNextPage, refetch } =
    useInfiniteQuery<
      { items: ClientRow[]; hasNextPage: boolean; totalCount: number },
      Error,
      InfiniteData<{ items: ClientRow[]; hasNextPage: boolean; totalCount: number }>,
      string[],
      number
    >({
      queryKey: queryKeys.clients.list(clientTypeId, debouncedSearch),
      queryFn: ({ pageParam }) =>
        fetchClientsPageAsync(pageParam, AppConstants.PAGINATION.DEFAULT_PAGE_SIZE, {
          clientTypeId: clientTypeId ?? undefined,
          search: debouncedSearch || undefined,
        }),
      initialPageParam: AppConstants.PAGINATION.DEFAULT_PAGE as number,
      getNextPageParam: (lastPage, pages) => (lastPage.hasNextPage ? pages.length + 1 : undefined),
      subscribed: isFocused,
    });

  const allClients = useMemo(() => data?.pages.flatMap((p) => p.items) ?? [], [data]);
  const totalCount = data?.pages[0]?.totalCount ?? 0;

  const onRefresh = useCallback(async () => {
    setRefreshing(true);
    await refetch();
    setRefreshing(false);
  }, [refetch]);

  const onEndReached = useCallback(() => {
    if (hasNextPage && !isFetchingNextPage) void fetchNextPage();
  }, [hasNextPage, isFetchingNextPage, fetchNextPage]);

  const onMenuPress = useCallback(() => {
    navigation.dispatch(DrawerActions.openDrawer());
  }, [navigation]);

  const onRowPress = useCallback(
    (id: number) => {
      navigation.navigate(AppConstants.SCREENS.MAIN.CLIENT_DETAIL, { clientId: id });
    },
    [navigation],
  );

  const onFab = useCallback(() => {
    navigation.navigate(AppConstants.SCREENS.MAIN.CLIENT_FORM, {});
  }, [navigation]);

  const onAddFirstClient = useCallback(() => {
    navigation.navigate(AppConstants.SCREENS.MAIN.CLIENT_FORM, {});
  }, [navigation]);

  const onListPdfPress = useCallback(() => {
    void downloadPdf(AppConstants.PDF.PATHS.CLIENT_LIST, AppConstants.PDF.FILENAMES.CLIENT_LIST);
  }, [downloadPdf]);

  return {
    rows: allClients,
    totalCount,
    search,
    filter,
    loading: isLoading,
    refreshing,
    isFetchingNextPage,
    onRefresh,
    onEndReached,
    onSearchChange: setSearch,
    onFilterChange: setFilter,
    onMenuPress,
    onRowPress,
    onFab,
    onAddFirstClient,
    onListPdfPress,
    isPdfDownloading,
  };
};
