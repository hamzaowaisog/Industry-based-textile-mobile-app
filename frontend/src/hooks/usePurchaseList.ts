import { useCallback, useMemo, useState } from 'react';

import { DrawerActions, useNavigation } from '@react-navigation/native';
import { NativeStackNavigationProp } from '@react-navigation/native-stack';
import { InfiniteData, useInfiniteQuery } from '@tanstack/react-query';

import { PURCHASE_STATUS_TAB_ID_MAP } from '@utils/helpers/purchaseContent';

import { AppConstants } from '@constants/appConstants';
import { queryKeys } from '@constants/queryKeys';

import { fetchPurchasesPageAsync } from '../core/purchases';
import type { PurchaseStackParamList } from '../types/navigation.types';
import type { PurchaseRow, PurchaseStatusTab } from '../types/purchases.types';
import { useDebouncedValue } from './useDebouncedValue';
import { usePdfDownload } from './usePdfDownload';
import { useRefreshOnFocus } from './useRefreshOnFocus';

export const usePurchaseList = () => {
  const navigation = useNavigation<NativeStackNavigationProp<PurchaseStackParamList>>();
  const isFocused = useRefreshOnFocus(queryKeys.purchases.list());

  const [refreshing, setRefreshing] = useState(false);
  const [activeTab, setActiveTab] = useState<PurchaseStatusTab>('all');
  const [search, setSearch] = useState('');
  const { downloadPdf, isDownloading: isPdfDownloading } = usePdfDownload();
  const debouncedSearch = useDebouncedValue(
    search.trim(),
    AppConstants.PAGINATION.SEARCH_DEBOUNCE_MS,
  );
  const statusId = PURCHASE_STATUS_TAB_ID_MAP[activeTab];

  const { data, isLoading, isFetchingNextPage, fetchNextPage, hasNextPage, refetch } =
    useInfiniteQuery<
      { items: PurchaseRow[]; hasNextPage: boolean; totalCount: number },
      Error,
      InfiniteData<{ items: PurchaseRow[]; hasNextPage: boolean; totalCount: number }>,
      string[],
      number
    >({
      queryKey: queryKeys.purchases.list(statusId, debouncedSearch),
      queryFn: ({ pageParam }) =>
        fetchPurchasesPageAsync(pageParam, AppConstants.PAGINATION.DEFAULT_PAGE_SIZE, {
          statusId: statusId ?? undefined,
          search: debouncedSearch || undefined,
        }),
      initialPageParam: AppConstants.PAGINATION.DEFAULT_PAGE as number,
      getNextPageParam: (lastPage, pages) => (lastPage.hasNextPage ? pages.length + 1 : undefined),
      subscribed: isFocused,
    });

  const allPurchases = useMemo(() => data?.pages.flatMap((p) => p.items) ?? [], [data]);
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

  const onPress = useCallback(
    (id: number) => {
      navigation.navigate(AppConstants.SCREENS.MAIN.PURCHASE_DETAIL, { purchaseId: id });
    },
    [navigation],
  );

  const onNewPurchase = useCallback(() => {
    navigation.navigate(AppConstants.SCREENS.MAIN.CREATE_PURCHASE, undefined);
  }, [navigation]);

  const onListPdfPress = useCallback(() => {
    void downloadPdf(
      AppConstants.PDF.PATHS.PURCHASE_LIST,
      AppConstants.PDF.FILENAMES.PURCHASE_LIST,
    );
  }, [downloadPdf]);

  return {
    purchases: allPurchases,
    totalCount,
    search,
    activeTab,
    loading: isLoading,
    refreshing,
    isFetchingNextPage,
    onTabChange: setActiveTab,
    onSearchChange: setSearch,
    onRefresh,
    onEndReached,
    onMenuPress,
    onPress,
    onNewPurchase,
    onListPdfPress,
    isPdfDownloading,
  };
};
