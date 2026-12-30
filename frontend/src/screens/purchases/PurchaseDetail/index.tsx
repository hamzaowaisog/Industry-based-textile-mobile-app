import React from 'react';

import { useRoute } from '@react-navigation/native';

import { PurchaseDetailComponent } from '@components/purchases/PurchaseDetailComponent';

import { usePurchaseDetail } from '@hooks/usePurchaseDetail';

import type { PurchaseDetailScreenProps } from '../../../types/navigation.types';

const PurchaseDetailScreen = () => {
  const route = useRoute<PurchaseDetailScreenProps['route']>();
  const { purchaseId } = route.params;
  const handlers = usePurchaseDetail(purchaseId);

  return <PurchaseDetailComponent {...handlers} />;
};

export default PurchaseDetailScreen;
