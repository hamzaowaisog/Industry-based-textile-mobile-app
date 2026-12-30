import {
  clientCreateClient,
  clientDeleteClientById,
  clientGetAllClients,
  clientGetAllClientsFiltered,
  clientSetClientActive,
  clientUpdateClientById,
} from '@api/generated/client/client';
import { reportGetClientDetailById } from '@api/generated/report/report';
import type {
  ClientCreateViewModel,
  ClientDtoPagedList,
  ClientGetAllClientsFilteredParams,
  ClientUpdateViewModel,
} from '@api/models';

import { parseApiError, parseApiResponse } from '@utils/helpers/apiResponse';
import { mapApiClientDetail, mapApiClientToRow } from '@utils/helpers/clientMappers';
import i18n from '@utils/i18n';

import { AppConstants } from '@constants/appConstants';

import type { ApiClientItem, ClientDetail, ClientRow } from '../types/clients.types';

export const fetchClientsAsync = async (): Promise<ApiClientItem[]> => {
  try {
    const res = await clientGetAllClients();
    const r = parseApiResponse<any[]>(res, '');
    if (!r.success || !r.data) return [];
    const rawData = r.data as any;
    const items: any[] = Array.isArray(rawData) ? rawData : (rawData?.items ?? []);
    return items.map((item: any) => ({
      id: item.id ?? 0,
      name: item.name ?? '',
      phone: item.phone ?? null,
      clientTypeId: item.clientTypeId ?? AppConstants.CLIENT_TYPE.CUSTOMER,
      outstandingBalance: item.outstandingBalance ?? null,
      openingBalance: item.openingBalance ?? null,
    }));
  } catch {
    return [];
  }
};

export const fetchClientsPageAsync = async (
  page: number,
  pageSize: number,
  filters: Omit<ClientGetAllClientsFilteredParams, 'page' | 'pageSize'> = {},
): Promise<{ items: ClientRow[]; hasNextPage: boolean; totalCount: number }> => {
  try {
    const res = await clientGetAllClientsFiltered({ page, pageSize, ...filters });
    const r = parseApiResponse<ClientDtoPagedList>(res, '');
    if (!r.success || !r.data) return { items: [], hasNextPage: false, totalCount: 0 };
    const items = (r.data.items ?? []).map((item) =>
      mapApiClientToRow({
        id: item.id ?? 0,
        name: item.name ?? '',
        phone: item.phone ?? null,
        clientTypeId: item.clientTypeId ?? AppConstants.CLIENT_TYPE.CUSTOMER,
        outstandingBalance: item.outstandingBalance ?? null,
        openingBalance: item.openingBalance ?? null,
      }),
    );
    return { items, hasNextPage: !!r.data.hasNextPage, totalCount: r.data.totalCount ?? 0 };
  } catch {
    return { items: [], hasNextPage: false, totalCount: 0 };
  }
};

export const fetchClientDetailAsync = async (clientId: number): Promise<ClientDetail | null> => {
  try {
    const res = await reportGetClientDetailById(clientId);
    const r = parseApiResponse<any>(res, '');
    if (!r.success || !r.data) return null;
    return mapApiClientDetail(r.data);
  } catch {
    return null;
  }
};

export const createClientAsync = async (
  values: ClientCreateViewModel,
): Promise<{ success: boolean; error?: string }> => {
  try {
    const res = await clientCreateClient(values);
    const r = parseApiResponse(res, i18n.t('common.errorGeneric'));
    if (!r.success) return { success: false, error: r.error };
    return { success: true };
  } catch (err) {
    return { success: false, error: parseApiError(err, i18n.t('common.errorGeneric')) };
  }
};

export const updateClientAsync = async (
  id: number,
  values: ClientUpdateViewModel,
): Promise<{ success: boolean; error?: string }> => {
  try {
    const res = await clientUpdateClientById(id, values);
    const r = parseApiResponse(res, i18n.t('common.errorGeneric'));
    if (!r.success) return { success: false, error: r.error };
    return { success: true };
  } catch (err) {
    return { success: false, error: parseApiError(err, i18n.t('common.errorGeneric')) };
  }
};

export const setClientActiveAsync = async (
  id: number,
  isActive: boolean,
): Promise<{ success: boolean; error?: string }> => {
  try {
    const res = await clientSetClientActive(id, { isActive });
    const r = parseApiResponse(res, i18n.t('common.errorGeneric'));
    if (!r.success) return { success: false, error: r.error };
    return { success: true };
  } catch (err) {
    return { success: false, error: parseApiError(err, i18n.t('common.errorGeneric')) };
  }
};

export const deleteClientAsync = async (
  id: number,
): Promise<{ success: boolean; error?: string }> => {
  try {
    const res = await clientDeleteClientById(id);
    const r = parseApiResponse(res, i18n.t('common.errorGeneric'));
    if (!r.success) return { success: false, error: r.error };
    return { success: true };
  } catch (err) {
    return { success: false, error: parseApiError(err, i18n.t('common.errorGeneric')) };
  }
};
