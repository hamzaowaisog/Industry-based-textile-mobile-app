import { create } from 'zustand';

import {
  changeInvoiceStatusAsync,
  createInvoiceAsync,
  deleteInvoiceAsync,
  updateInvoiceAsync,
} from '../core/invoices';
import type {
  CreateInvoiceFormValues,
  EditInvoiceFormValues,
  InvoiceStore,
} from '../types/invoices.types';

export const useInvoiceStore = create<InvoiceStore>((set) => ({
  submitting: false,
  error: null,

  createInvoice: async (values) => {
    set({ submitting: true });
    const result = await createInvoiceAsync(values);
    set({ submitting: false });
    return result;
  },

  updateInvoice: async (invoiceId, values) => {
    set({ submitting: true });
    const result = await updateInvoiceAsync(invoiceId, values);
    set({ submitting: false });
    return result;
  },

  changeInvoiceStatus: async (invoiceId, statusId) => {
    set({ submitting: true });
    const result = await changeInvoiceStatusAsync(invoiceId, statusId);
    set({ submitting: false });
    return result;
  },

  deleteInvoice: (invoiceId) => deleteInvoiceAsync(invoiceId),
}));
