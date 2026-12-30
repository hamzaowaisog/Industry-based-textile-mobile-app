import { useCallback, useMemo, useState } from 'react';

import { DrawerActions, useNavigation } from '@react-navigation/native';
import { NativeStackNavigationProp } from '@react-navigation/native-stack';
import { InfiniteData, useInfiniteQuery, useQuery } from '@tanstack/react-query';

import { PAYMENT_DIRECTION_TAB_ID_MAP } from '@utils/helpers/paymentContent';

import { AppConstants } from '@constants/appConstants';
import { queryKeys } from '@constants/queryKeys';

import { fetchPaymentsPageAsync, fetchPaymentsSummaryAsync } from '../core/payments';
import type { PaymentStackParamList } from '../types/navigation.types';
import type { PaymentDirectionTab, PaymentRow } from '../types/payments.types';
import { useDebouncedValue } from './useDebouncedValue';
import { usePdfDownload } from './usePdfDownload';
import { useRefreshOnFocus } from './useRefreshOnFocus';

export const usePaymentList = () => {
  const navigation = useNavigation<NativeStackNavigationProp<PaymentStackParamList>>();
  const isFocused = useRefreshOnFocus(queryKeys.payments.list(), queryKeys.payments.summary());

  const [refreshing, setRefreshing] = useState(false);
  const [activeTab, setActiveTab] = useState<PaymentDirectionTab>('all');
  const [search, setSearch] = useState('');
  const { downloadPdf, isDownloading: isPdfDownloading } = usePdfDownload();
  const debouncedSearch = useDebouncedValue(
    search.trim(),
    AppConstants.PAGINATION.SEARCH_DEBOUNCE_MS,
  );
  const directionId = PAYMENT_DIRECTION_TAB_ID_MAP[activeTab];

  const { data, isLoading, isFetchingNextPage, fetchNextPage, hasNextPage, refetch } =
    useInfiniteQuery<
      { items: PaymentRow[]; hasNextPage: boolean },
      Error,
      InfiniteData<{ items: PaymentRow[]; hasNextPage: boolean }>,
      string[],
      number
    >({
      queryKey: queryKeys.payments.list(directionId, debouncedSearch),
      queryFn: ({ pageParam }) =>
        fetchPaymentsPageAsync(pageParam, AppConstants.PAGINATION.DEFAULT_PAGE_SIZE, {
          directionId: directionId ?? undefined,
          search: debouncedSearch || undefined,
        }),
      initialPageParam: AppConstants.PAGINATION.DEFAULT_PAGE as number,
      getNextPageParam: (lastPage, pages) => (lastPage.hasNextPage ? pages.length + 1 : undefined),
      subscribed: isFocused,
    });

  const { data: summary, refetch: refetchSummary } = useQuery({
    queryKey: queryKeys.payments.summary(),
    queryFn: fetchPaymentsSummaryAsync,
    subscribed: isFocused,
  });

  const allPayments = useMemo(() => data?.pages.flatMap((p) => p.items) ?? [], [data]);

  const totalReceived = summary?.totalReceived ?? 0;
  const totalPaid = summary?.totalPaid ?? 0;
  const totalCount = summary?.totalCount ?? 0;

  const onRefresh = useCallback(async () => {
    setRefreshing(true);
    await Promise.all([refetch(), refetchSummary()]);
    setRefreshing(false);
  }, [refetch, refetchSummary]);

  const onEndReached = useCallback(() => {
    if (hasNextPage && !isFetchingNextPage) void fetchNextPage();
  }, [hasNextPage, isFetchingNextPage, fetchNextPage]);

  const onMenuPress = useCallback(() => {
    navigation.dispatch(DrawerActions.openDrawer());
  }, [navigation]);

  const onPress = useCallback(
    (id: number) => {
      navigation.navigate(AppConstants.SCREENS.MAIN.PAYMENT_DETAIL, { paymentId: id });
    },
    [navigation],
  );

  const onRecordPayment = useCallback(() => {
    navigation.navigate(AppConstants.SCREENS.MAIN.RECORD_PAYMENT, undefined);
  }, [navigation]);

  const onListPdfPress = useCallback(() => {
    void downloadPdf(AppConstants.PDF.PATHS.PAYMENT_LIST, AppConstants.PDF.FILENAMES.PAYMENT_LIST);
  }, [downloadPdf]);

  return {
    payments: allPayments,
    totalCount,
    totalReceived,
    totalPaid,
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
    onRecordPayment,
    onListPdfPress,
    isPdfDownloading,
  };
};
