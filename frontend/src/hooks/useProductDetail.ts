import { useCallback, useMemo, useState } from 'react';

import { Alert } from 'react-native';

import { useNavigation } from '@react-navigation/native';
import { NativeStackNavigationProp } from '@react-navigation/native-stack';
import { useQuery } from '@tanstack/react-query';

import { buildChartData, computeTrendPct } from '@utils/helpers/productMappers';
import i18n from '@utils/i18n';
import { showSuccess } from '@utils/toast';

import { AppConstants } from '@constants/appConstants';
import { queryKeys } from '@constants/queryKeys';

import {
  deleteProductAsync,
  fetchProductDetailAsync,
  fetchProductMovementsAsync,
} from '../core/products';
import type { ProductStackParamList } from '../types/navigation.types';
import { usePdfDownload } from './usePdfDownload';
import { useRefreshOnFocus } from './useRefreshOnFocus';

export const useProductDetail = (productId: number) => {
  const navigation = useNavigation<NativeStackNavigationProp<ProductStackParamList>>();
  const [submitting, setSubmitting] = useState(false);
  const { downloadPdf, isDownloading: isDossierPdfDownloading } = usePdfDownload();
  const isFocused = useRefreshOnFocus(queryKeys.products.detail(productId));

  const {
    data: product,
    isLoading: productLoading,
    refetch: refetchProduct,
  } = useQuery({
    queryKey: queryKeys.products.detail(productId),
    queryFn: () => fetchProductDetailAsync(productId),
    enabled: !!productId,
    subscribed: isFocused,
  });

  const { data: movements = [], isLoading: movementsLoading } = useQuery({
    queryKey: queryKeys.products.movements(productId),
    queryFn: () => fetchProductMovementsAsync(productId),
    enabled: !!productId,
    subscribed: isFocused,
  });

  const chartData = useMemo(
    () => (product ? buildChartData(movements, product.stock) : []),
    [movements, product],
  );

  const trendPct = useMemo(() => computeTrendPct(chartData), [chartData]);

  const recentMovements = useMemo(
    () =>
      [...movements]
        .sort((a, b) => new Date(b.rawDate).getTime() - new Date(a.rawDate).getTime())
        .slice(0, AppConstants.PRODUCT.RECENT_MOVEMENTS),
    [movements],
  );

  const loading = productLoading || movementsLoading;

  const onBack = useCallback(() => {
    navigation.goBack();
  }, [navigation]);

  const onEdit = useCallback(() => {
    navigation.navigate(AppConstants.SCREENS.MAIN.PRODUCT_FORM, { productId });
  }, [navigation, productId]);

  const onViewAllMovements = useCallback(() => {
    navigation.navigate(AppConstants.SCREENS.MAIN.STOCK_MOVE_LIST as any);
  }, [navigation]);

  const onDelete = useCallback(() => {
    if (!product) return;
    Alert.alert(
      i18n.t('products.deleteTitle'),
      i18n.t('products.deleteMessage', { name: product.name }),
      [
        { text: i18n.t('common.cancel'), style: 'cancel' },
        {
          text: i18n.t('common.delete'),
          style: 'destructive',
          onPress: async () => {
            setSubmitting(true);
            const result = await deleteProductAsync(productId);
            setSubmitting(false);
            if (result.success) {
              showSuccess(i18n.t('products.deleteSuccess'), '');
              navigation.goBack();
            } else {
              Alert.alert(i18n.t('common.error'), result.error ?? i18n.t('common.errorGeneric'));
            }
          },
        },
      ],
    );
  }, [product, productId, navigation]);

  const onDossierPdfPress = useCallback(() => {
    void downloadPdf(
      AppConstants.PDF.PATHS.productDossier(productId),
      AppConstants.PDF.FILENAMES.productDossier(productId),
    );
  }, [downloadPdf, productId]);

  return {
    product: product ?? null,
    movements: recentMovements,
    chartData,
    trendPct,
    loading,
    submitting,
    onBack,
    onEdit,
    onDelete,
    onViewAllMovements,
    onDossierPdfPress,
    isDossierPdfDownloading,
    refetch: refetchProduct,
  };
};
