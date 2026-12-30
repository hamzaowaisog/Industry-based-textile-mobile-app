import { create } from 'zustand';

import { createExpenseAsync, deleteExpenseAsync, updateExpenseAsync } from '../core/expenses';
import type {
  AddExpenseFormValues,
  EditExpenseFormValues,
  ExpenseStore,
} from '../types/expenses.types';

export const useExpenseStore = create<ExpenseStore>((set) => ({
  submitting: false,
  error: null,

  createExpense: async (values: AddExpenseFormValues) => {
    set({ submitting: true });
    const result = await createExpenseAsync(values);
    set({ submitting: false });
    return result;
  },

  updateExpense: async (expenseId, values: EditExpenseFormValues) => {
    set({ submitting: true });
    const result = await updateExpenseAsync(expenseId, values);
    set({ submitting: false });
    return result;
  },

  deleteExpense: (expenseId) => deleteExpenseAsync(expenseId),
}));
