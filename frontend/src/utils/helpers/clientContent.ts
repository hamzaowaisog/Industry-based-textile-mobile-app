import { AppConstants } from '@constants/appConstants';

import type { ClientFilter, ClientFilterOption } from '../../types/clients.types';

export const CLIENT_FILTER_TYPE_ID_MAP: Record<ClientFilter, number | null> = {
  all: null,
  customers: AppConstants.CLIENT_TYPE.CUSTOMER,
  suppliers: AppConstants.CLIENT_TYPE.SUPPLIER,
};

export const CLIENT_FILTER_OPTIONS: ClientFilterOption[] = [
  { value: 'all', labelKey: 'clients.filterAll' },
  { value: 'customers', labelKey: 'clients.filterCustomers' },
  { value: 'suppliers', labelKey: 'clients.filterSuppliers' },
];
