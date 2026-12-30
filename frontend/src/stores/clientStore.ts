import { create } from 'zustand';

import type { ClientCreateViewModel, ClientUpdateViewModel } from '@api/models';

import {
  createClientAsync,
  deleteClientAsync,
  setClientActiveAsync,
  updateClientAsync,
} from '../core/clients';
import type { ClientStore } from '../types/clients.types';

export const useClientStore = create<ClientStore>((set) => ({
  submitting: false,
  error: null,

  createClient: async (values) => {
    set({ submitting: true });
    const payload: ClientCreateViewModel = {
      name: values.name.trim(),
      clientTypeId: values.clientTypeId,
      phone: values.phone.trim() || null,
      address: values.address.trim() || null,
      creditLimit: values.creditLimit ? parseFloat(values.creditLimit) : null,
      openingBalance: values.openingBalance ? parseFloat(values.openingBalance) : null,
      notes: values.notes.trim() || null,
      isActive: true,
    };
    const result = await createClientAsync(payload);
    set({ submitting: false });
    return result;
  },

  updateClient: async (serverId, values) => {
    set({ submitting: true });
    const payload: ClientUpdateViewModel = {
      name: values.name.trim(),
      clientTypeId: values.clientTypeId,
      phone: values.phone.trim() || null,
      address: values.address.trim() || null,
      creditLimit: values.creditLimit ? parseFloat(values.creditLimit) : null,
      openingBalance: values.openingBalance ? parseFloat(values.openingBalance) : null,
      notes: values.notes.trim() || null,
      isActive: true,
    };
    const result = await updateClientAsync(serverId, payload);
    set({ submitting: false });
    return result;
  },

  deleteClient: (serverId) => deleteClientAsync(serverId),

  setClientActive: (serverId, isActive) => setClientActiveAsync(serverId, isActive),
}));
