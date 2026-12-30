import { useCallback, useMemo, useState } from 'react';

import { DrawerActions, useNavigation } from '@react-navigation/native';
import { NativeStackNavigationProp } from '@react-navigation/native-stack';
import { InfiniteData, useInfiniteQuery, useQuery } from '@tanstack/react-query';

import { AppConstants } from '@constants/appConstants';
import { queryKeys } from '@constants/queryKeys';

import {
  fetchStockMovementsPageAsync,
  fetchStockMovementsSummaryAsync,
} from '../core/stockMovements';
import type { StockStackParamList } from '../types/navigation.types';
import type { StockMoveListFilter, StockMoveRow } from '../types/stockMovements.types';
import { usePdfDownload } from './usePdfDownload';
import { useRefreshOnFocus } from './useRefreshOnFocus';

const { IN, OUT } = AppConstants.MOVEMENT_TYPE;

export const useStockMoveList = () => {
  const navigation = useNavigation<NativeStackNavigationProp<StockStackParamList>>();
  const isFocused = useRefreshOnFocus(
    queryKeys.stockMovements.list(),
    queryKeys.stockMovements.summary(),
  );

  const [refreshing, setRefreshing] = useState(false);
  const [activeFilter, setActiveFilter] = useState<StockMoveListFilter>('all');
  const [search, setSearch] = useState('');
  const { downloadPdf, isDownloading: isPdfDownloading } = usePdfDownload();

  const { data, isLoading, isFetchingNextPage, fetchNextPage, hasNextPage, refetch } =
    useInfiniteQuery<
      { items: StockMoveRow[]; hasNextPage: boolean; totalCount: number },
      Error,
      InfiniteData<{ items: StockMoveRow[]; hasNextPage: boolean; totalCount: number }>,
      string[],
      number
    >({
      queryKey: queryKeys.stockMovements.list(),
      queryFn: ({ pageParam }) =>
        fetchStockMovementsPageAsync(pageParam, AppConstants.PAGINATION.DEFAULT_PAGE_SIZE),
      initialPageParam: AppConstants.PAGINATION.DEFAULT_PAGE as number,
      getNextPageParam: (lastPage, pages) => (lastPage.hasNextPage ? pages.length + 1 : undefined),
      subscribed: isFocused,
    });

  const { data: summary, refetch: refetchSummary } = useQuery({
    queryKey: queryKeys.stockMovements.summary(),
    queryFn: fetchStockMovementsSummaryAsync,
    subscribed: isFocused,
  });

  const allMovements = useMemo(() => data?.pages.flatMap((p) => p.items) ?? [], [data]);
  const totalCount = data?.pages[0]?.totalCount ?? 0;

  const totalIn = summary?.totalIn ?? 0;
  const totalOut = summary?.totalOut ?? 0;
  const totalInUnitLabel = summary?.totalInUnitLabel ?? '';
  const totalOutUnitLabel = summary?.totalOutUnitLabel ?? '';

  const filtered = useMemo(() => {
    let result = allMovements;
    if (activeFilter === 'in') result = result.filter((m) => m.movementTypeId === IN);
    else if (activeFilter === 'out') result = result.filter((m) => m.movementTypeId === OUT);
    else if (activeFilter === 'adj')
      result = result.filter((m) => m.movementTypeId === AppConstants.MOVEMENT_TYPE.ADJUSTMENT);

    if (search.trim()) {
      const q = search.trim().toLowerCase();
      result = result.filter(
        (m) =>
          m.productName.toLowerCase().includes(q) || m.movementSourceName.toLowerCase().includes(q),
      );
    }
    return result;
  }, [allMovements, activeFilter, search]);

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
      navigation.navigate(AppConstants.SCREENS.MAIN.STOCK_MOVE_DETAIL, { movementId: id });
    },
    [navigation],
  );

  const onAddStockMove = useCallback(() => {
    navigation.navigate(AppConstants.SCREENS.MAIN.ADD_STOCK_MOVE);
  }, [navigation]);

  const onListPdfPress = useCallback(() => {
    void downloadPdf(
      AppConstants.PDF.PATHS.STOCK_MOVEMENT_LIST,
      AppConstants.PDF.FILENAMES.STOCK_MOVEMENT_LIST,
    );
  }, [downloadPdf]);

  return {
    movements: filtered,
    totalCount,
    totalIn,
    totalOut,
    totalInUnitLabel,
    totalOutUnitLabel,
    loading: isLoading,
    refreshing,
    isFetchingNextPage,
    activeFilter,
    search,
    onSearchChange: setSearch,
    onFilterChange: setActiveFilter,
    onRefresh,
    onEndReached,
    onMenuPress,
    onPress,
    onAddStockMove,
    onListPdfPress,
    isPdfDownloading,
  };
};
