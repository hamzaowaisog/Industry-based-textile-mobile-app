import { useCallback, useMemo } from 'react';

import { useNavigation } from '@react-navigation/native';
import { NativeStackNavigationProp } from '@react-navigation/native-stack';
import { useQuery } from '@tanstack/react-query';

import { AppConstants } from '@constants/appConstants';
import { queryKeys } from '@constants/queryKeys';

import { fetchExpenseCategoryBreakdownAsync } from '../core/expenses';
import { fetchSummaryTotalsAsync } from '../core/report';
import type { ReportStackParamList } from '../types/navigation.types';
import { buildSummaryTrends } from '../utils/helpers/reportsContent';
import { usePdfDownload } from './usePdfDownload';
import { useRefreshOnFocus } from './useRefreshOnFocus';

export const useSummaryReport = () => {
  const navigation = useNavigation<NativeStackNavigationProp<ReportStackParamList>>();
  const isFocused = useRefreshOnFocus(queryKeys.reports.all);
  const { downloadPdf, isDownloading: isPdfDownloading } = usePdfDownload();

  const {
    data: totals,
    isLoading,
    refetch,
  } = useQuery({
    queryKey: queryKeys.reports.summary(),
    queryFn: fetchSummaryTotalsAsync,
    subscribed: isFocused,
  });

  const { data: expenseBreakdown, refetch: refetchExpenseBreakdown } = useQuery({
    queryKey: queryKeys.reports.summaryExpenseBreakdown(),
    queryFn: fetchExpenseCategoryBreakdownAsync,
    subscribed: isFocused,
  });

  const onBack = useCallback(() => navigation.goBack(), [navigation]);

  const onPdfPress = useCallback(() => {
    void downloadPdf(
      AppConstants.PDF.PATHS.SUMMARY_REPORT,
      AppConstants.PDF.FILENAMES.SUMMARY_REPORT,
    );
  }, [downloadPdf]);

  const trends = useMemo(() => (totals ? buildSummaryTrends(totals) : []), [totals]);

  return {
    totals: totals ?? null,
    expenseCategories: expenseBreakdown?.categories ?? [],
    trends,
    loading: isLoading,
    onBack,
    onPdfPress,
    isPdfDownloading,
  };
};
