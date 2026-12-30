import { useCallback, useMemo, useState } from 'react';

import { DrawerActions, useNavigation } from '@react-navigation/native';
import { NativeStackNavigationProp } from '@react-navigation/native-stack';
import { InfiniteData, useInfiniteQuery } from '@tanstack/react-query';

import { STATUS_TAB_ID_MAP } from '@utils/helpers/orderContent';

import { AppConstants } from '@constants/appConstants';
import { queryKeys } from '@constants/queryKeys';

import { fetchOrdersPageAsync } from '../core/orders';
import type { OrderStackParamList } from '../types/navigation.types';
import type { OrderRow, OrderStatusTab } from '../types/orders.types';
import { useDebouncedValue } from './useDebouncedValue';
import { usePdfDownload } from './usePdfDownload';
import { useRefreshOnFocus } from './useRefreshOnFocus';

export const useOrderList = () => {
  const navigation = useNavigation<NativeStackNavigationProp<OrderStackParamList>>();
  const isFocused = useRefreshOnFocus(queryKeys.orders.list());

  const [refreshing, setRefreshing] = useState(false);
  const [activeTab, setActiveTab] = useState<OrderStatusTab>('all');
  const [search, setSearch] = useState('');
  const { downloadPdf, isDownloading: isPdfDownloading } = usePdfDownload();
  const debouncedSearch = useDebouncedValue(
    search.trim(),
    AppConstants.PAGINATION.SEARCH_DEBOUNCE_MS,
  );
  const statusId = STATUS_TAB_ID_MAP[activeTab];

  const { data, isLoading, isFetchingNextPage, fetchNextPage, hasNextPage, refetch } =
    useInfiniteQuery<
      { items: OrderRow[]; hasNextPage: boolean; totalCount: number },
      Error,
      InfiniteData<{ items: OrderRow[]; hasNextPage: boolean; totalCount: number }>,
      string[],
      number
    >({
      queryKey: queryKeys.orders.list(statusId, debouncedSearch),
      queryFn: ({ pageParam }) =>
        fetchOrdersPageAsync(pageParam, AppConstants.PAGINATION.DEFAULT_PAGE_SIZE, {
          statusId: statusId ?? undefined,
          search: debouncedSearch || undefined,
        }),
      initialPageParam: AppConstants.PAGINATION.DEFAULT_PAGE as number,
      getNextPageParam: (lastPage, pages) => (lastPage.hasNextPage ? pages.length + 1 : undefined),
      subscribed: isFocused,
    });

  const allOrders = useMemo(() => data?.pages.flatMap((p) => p.items) ?? [], [data]);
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
      navigation.navigate(AppConstants.SCREENS.MAIN.ORDER_DETAIL, { orderId: id });
    },
    [navigation],
  );

  const onNewOrder = useCallback(() => {
    navigation.navigate(AppConstants.SCREENS.MAIN.CREATE_ORDER, undefined);
  }, [navigation]);

  const onListPdfPress = useCallback(() => {
    void downloadPdf(AppConstants.PDF.PATHS.ORDER_LIST, AppConstants.PDF.FILENAMES.ORDER_LIST);
  }, [downloadPdf]);

  return {
    orders: allOrders,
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
    onNewOrder,
    onListPdfPress,
    isPdfDownloading,
  };
};
