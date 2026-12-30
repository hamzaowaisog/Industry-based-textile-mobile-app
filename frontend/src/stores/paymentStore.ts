import { create } from 'zustand';

import {
  createPaymentAsync,
  deletePaymentAsync,
  reversePaymentAsync,
  updatePaymentAsync,
} from '../core/payments';
import type {
  EditPaymentFormValues,
  PaymentStore,
  RecordPaymentFormValues,
} from '../types/payments.types';

export const usePaymentStore = create<PaymentStore>((set) => ({
  submitting: false,
  error: null,

  createPayment: async (values: RecordPaymentFormValues) => {
    console.log('createPayment', values);
    set({ submitting: true });
    const result = await createPaymentAsync(values);
    set({ submitting: false });
    return result;
  },

  updatePayment: async (paymentId, values: EditPaymentFormValues) => {
    set({ submitting: true });
    const result = await updatePaymentAsync(paymentId, values);
    set({ submitting: false });
    return result;
  },

  reversePayment: async (paymentId, notes) => {
    set({ submitting: true });
    const result = await reversePaymentAsync(paymentId, notes);
    set({ submitting: false });
    return result;
  },

  deletePayment: (paymentId) => deletePaymentAsync(paymentId),
}));
