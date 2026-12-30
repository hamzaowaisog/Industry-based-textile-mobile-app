import { create } from 'zustand';

import { createOrderAsync, deleteOrderAsync, updateOrderAsync } from '../core/orders';
import type { CreateOrderFormValues, OrderStore } from '../types/orders.types';

export const useOrderStore = create<OrderStore>((set) => ({
  submitting: false,
  error: null,

  createOrder: async (values: CreateOrderFormValues) => {
    set({ submitting: true });
    const result = await createOrderAsync(values);
    set({ submitting: false });
    return result;
  },

  updateOrder: async (id, statusId, notes) => {
    set({ submitting: true });
    const result = await updateOrderAsync(id, statusId, notes);
    set({ submitting: false });
    return result;
  },

  deleteOrder: (id) => deleteOrderAsync(id),
}));
