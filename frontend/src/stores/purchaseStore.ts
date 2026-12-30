import { create } from 'zustand';

import { createPurchaseAsync, deletePurchaseAsync, updatePurchaseAsync } from '../core/purchases';
import type { CreatePurchaseFormValues, PurchaseStore } from '../types/purchases.types';

export const usePurchaseStore = create<PurchaseStore>((set) => ({
  submitting: false,
  error: null,

  createPurchase: async (values: CreatePurchaseFormValues) => {
    set({ submitting: true });
    const result = await createPurchaseAsync(values);
    set({ submitting: false });
    return result;
  },

  updatePurchase: async (id, statusId, paymentTypeId, notes) => {
    set({ submitting: true });
    const result = await updatePurchaseAsync(id, statusId, paymentTypeId, notes);
    set({ submitting: false });
    return result;
  },

  deletePurchase: (id) => deletePurchaseAsync(id),
}));
