import { create } from 'zustand';

import {
  createStockMovementAsync,
  deleteStockMovementAsync,
  updateStockMovementAsync,
} from '../core/stockMovements';
import type {
  AddStockMoveFormValues,
  EditStockMoveFormValues,
  StockMovementStore,
} from '../types/stockMovements.types';

export const useStockMovementStore = create<StockMovementStore>((set) => ({
  submitting: false,
  error: null,

  createMovement: async (values: AddStockMoveFormValues) => {
    set({ submitting: true });
    const result = await createStockMovementAsync(values);
    set({ submitting: false });
    return result;
  },

  updateMovement: async (movementId, values: EditStockMoveFormValues) => {
    set({ submitting: true });
    const result = await updateStockMovementAsync(movementId, values);
    set({ submitting: false });
    return result;
  },

  deleteMovement: (movementId) => deleteStockMovementAsync(movementId),
}));
