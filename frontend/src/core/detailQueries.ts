import { queryOptions } from '@tanstack/react-query';

import { queryKeys } from '@constants/queryKeys';

import { fetchClientDetailAsync } from './clients';
import { fetchExpenseDetailAsync } from './expenses';
import { fetchInvoiceDetailAsync } from './invoices';
import { fetchOrderDetailAsync } from './orders';
import { fetchPaymentDetailAsync } from './payments';
import { fetchPurchaseDetailAsync } from './purchases';
import { fetchStockMovementDetailAsync } from './stockMovements';

// Core fetchers return null on failure; React Query needs a throw to report an error state.
const orThrow = async <T>(pending: Promise<T | null>): Promise<T> => {
  const value = await pending;
  if (value == null) throw new Error('Record not found');
  return value;
};

// Shared by each detail screen and its edit screen, so both read one cache entry.
export const clientDetailQuery = (id: number) =>
  queryOptions({
    queryKey: queryKeys.clients.detail(id),
    queryFn: () => orThrow(fetchClientDetailAsync(id)),
  });

export const orderDetailQuery = (id: number) =>
  queryOptions({
    queryKey: queryKeys.orders.detail(id),
    queryFn: () => orThrow(fetchOrderDetailAsync(id)),
  });

export const purchaseDetailQuery = (id: number) =>
  queryOptions({
    queryKey: queryKeys.purchases.detail(id),
    queryFn: () => orThrow(fetchPurchaseDetailAsync(id)),
  });

export const paymentDetailQuery = (id: number) =>
  queryOptions({
    queryKey: queryKeys.payments.detail(id),
    queryFn: () => orThrow(fetchPaymentDetailAsync(id)),
  });

export const invoiceDetailQuery = (id: number) =>
  queryOptions({
    queryKey: queryKeys.invoices.detail(id),
    queryFn: () => orThrow(fetchInvoiceDetailAsync(id)),
  });

export const expenseDetailQuery = (id: number) =>
  queryOptions({
    queryKey: queryKeys.expenses.detail(id),
    queryFn: () => orThrow(fetchExpenseDetailAsync(id)),
  });

export const stockMovementDetailQuery = (id: number) =>
  queryOptions({
    queryKey: queryKeys.stockMovements.detail(id),
    queryFn: () => orThrow(fetchStockMovementDetailAsync(id)),
  });
