import { useCallback, useMemo, useState } from 'react';

import { DrawerActions, useNavigation } from '@react-navigation/native';
import { NativeStackNavigationProp } from '@react-navigation/native-stack';
import { InfiniteData, useInfiniteQuery, useQuery } from '@tanstack/react-query';

import { useMetaStore } from '@stores/metaStore';

import { buildExpenseMonthSummary } from '@utils/helpers/expenseMappers';

import { AppConstants } from '@constants/appConstants';
import { queryKeys } from '@constants/queryKeys';

import { fetchExpenseMonthRowsAsync, fetchExpensesPageAsync } from '../core/expenses';
import type { ExpenseCategoryFilter, ExpenseRow } from '../types/expenses.types';
import type { ExpenseStackParamList } from '../types/navigation.types';
import { usePdfDownload } from './usePdfDownload';
import { useRefreshOnFocus } from './useRefreshOnFocus';

export const useExpenseList = () => {
  const navigation = useNavigation<NativeStackNavigationProp<ExpenseStackParamList>>();
  const isFocused = useRefreshOnFocus(queryKeys.expenses.all);
  const getList = useMetaStore((s) => s.getList);

  const [refreshing, setRefreshing] = useState(false);
  const [search, setSearch] = useState('');
  const [activeCategory, setActiveCategory] = useState<ExpenseCategoryFilter>('all');
  const { downloadPdf, isDownloading: isPdfDownloading } = usePdfDownload();

  const categories = useMemo(
    () =>
      getList(AppConstants.META.EXPENSE_TYPES).map((e) => ({
        id: e.id ?? 0,
        name: e.name ?? '',
      })),
    [getList],
  );

  const categoryFilterId = activeCategory === 'all' ? undefined : activeCategory;

  const { data, isLoading, isFetchingNextPage, fetchNextPage, hasNextPage, refetch } =
    useInfiniteQuery<
      { items: ExpenseRow[]; hasNextPage: boolean; totalCount: number },
      Error,
      InfiniteData<{ items: ExpenseRow[]; hasNextPage: boolean; totalCount: number }>,
      string[],
      number
    >({
      queryKey: queryKeys.expenses.list(),
      queryFn: ({ pageParam }) =>
        fetchExpensesPageAsync(pageParam, AppConstants.PAGINATION.DEFAULT_PAGE_SIZE),
      initialPageParam: AppConstants.PAGINATION.DEFAULT_PAGE as number,
      getNextPageParam: (lastPage, pages) => (lastPage.hasNextPage ? pages.length + 1 : undefined),
      subscribed: isFocused,
    });

  const {
    data: monthRows,
    isFetching: summaryFetching,
    refetch: refetchSummary,
  } = useQuery({
    queryKey: queryKeys.expenses.monthSummary(categoryFilterId ?? 'all'),
    queryFn: () => fetchExpenseMonthRowsAsync(categoryFilterId),
    subscribed: isFocused,
  });

  const allExpenses = useMemo(() => data?.pages.flatMap((p) => p.items) ?? [], [data]);
  const totalCount = data?.pages[0]?.totalCount ?? 0;

  const filtered = useMemo(() => {
    let result = allExpenses;
    if (activeCategory !== 'all') {
      result = result.filter((e) => e.expenseTypeId === activeCategory);
    }
    if (search.trim()) {
      const q = search.toLowerCase();
      result = result.filter(
        (e) =>
          (e.notes ?? '').toLowerCase().includes(q) || e.expenseTypeName.toLowerCase().includes(q),
      );
    }
    return result;
  }, [allExpenses, search, activeCategory]);

  const activeCategoryName = useMemo(() => {
    if (activeCategory === 'all') return null;
    return categories.find((c) => c.id === activeCategory)?.name ?? null;
  }, [activeCategory, categories]);

  const summary = useMemo(() => {
    if (!monthRows) return null;
    let rows = monthRows;
    if (search.trim()) {
      const q = search.toLowerCase();
      rows = rows.filter(
        (e) =>
          (e.notes ?? '').toLowerCase().includes(q) || e.expenseTypeName.toLowerCase().includes(q),
      );
    }
    return buildExpenseMonthSummary(rows);
  }, [monthRows, search]);

  const isFiltered = activeCategory !== 'all' || search.trim().length > 0;
  const displayCount = isFiltered ? (summary?.entryCount ?? 0) : totalCount;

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
      navigation.navigate(AppConstants.SCREENS.MAIN.EXPENSE_DETAIL, { expenseId: id });
    },
    [navigation],
  );

  const onAddExpense = useCallback(() => {
    navigation.navigate(AppConstants.SCREENS.MAIN.ADD_EXPENSE);
  }, [navigation]);

  const onListPdfPress = useCallback(() => {
    void downloadPdf(AppConstants.PDF.PATHS.EXPENSE_LIST, AppConstants.PDF.FILENAMES.EXPENSE_LIST);
  }, [downloadPdf]);

  return {
    expenses: filtered,
    totalCount: displayCount,
    summary,
    summaryLoading: summaryFetching && !refreshing,
    summaryLabelKey: isFiltered ? 'expenses.filteredTotal' : 'expenses.thisMonth',
    summaryLabelName: activeCategoryName,
    isFiltered,
    search,
    loading: isLoading,
    refreshing,
    isFetchingNextPage,
    categories,
    activeCategory,
    onSearchChange: setSearch,
    onCategoryChange: setActiveCategory,
    onRefresh,
    onEndReached,
    onMenuPress,
    onPress,
    onAddExpense,
    onListPdfPress,
    isPdfDownloading,
  };
};
