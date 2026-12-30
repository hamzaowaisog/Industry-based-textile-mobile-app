import axios, { AxiosRequestConfig } from 'axios';
import Constants from 'expo-constants';
import * as SecureStore from 'expo-secure-store';

import { invalidateAfterWrite } from '@api/queryClient';

import { AppConstants } from '@constants/appConstants';

import { forceLogout } from './forceLogout';

const API_URL: string = Constants.expoConfig?.extra?.apiUrl;
console.log('[axiosInstance] API_URL =', API_URL);

const client = axios.create({
  baseURL: API_URL,
  timeout: AppConstants.HTTP.TIMEOUT_MS,
  headers: { 'Content-Type': 'application/json' },
});

client.interceptors.request.use(async (config) => {
  const token = await SecureStore.getItemAsync(AppConstants.SECURE_STORE.ACCESS_TOKEN);
  if (token) config.headers.Authorization = `Bearer ${token}`;
  return config;
});

let refreshPromise: Promise<string> | null = null;

const refreshAccessToken = async (): Promise<string> => {
  const refreshToken = await SecureStore.getItemAsync(AppConstants.SECURE_STORE.REFRESH_TOKEN);
  if (!refreshToken) throw new Error('No refresh token available');

  const { data } = await axios.post(
    `${API_URL}/api/Auth/refresh`,
    { refreshToken },
    { timeout: AppConstants.HTTP.TIMEOUT_MS },
  );
  await SecureStore.setItemAsync(AppConstants.SECURE_STORE.ACCESS_TOKEN, data.data.token);
  await SecureStore.setItemAsync(AppConstants.SECURE_STORE.REFRESH_TOKEN, data.data.refreshToken);
  client.defaults.headers.common.Authorization = `Bearer ${data.data.token}`;
  return data.data.token;
};

export const ensureFreshAccessToken = async (): Promise<string> => {
  refreshPromise ??= refreshAccessToken().finally(() => {
    refreshPromise = null;
  });
  return refreshPromise;
};

client.interceptors.response.use(
  (response) => {
    if (response.config.method?.toUpperCase() !== AppConstants.HTTP.METHOD.GET) {
      invalidateAfterWrite(response.config.url);
    }
    return response;
  },
  async (error) => {
    const original: AxiosRequestConfig & { _retry?: boolean } = error.config;
    if (error.response?.status === AppConstants.HTTP.UNAUTHORIZED && !original._retry) {
      original._retry = true;
      try {
        const token = await ensureFreshAccessToken();
        original.headers = { ...original.headers, Authorization: `Bearer ${token}` };
        return client(original as AxiosRequestConfig);
      } catch (refreshError) {
        // No signal, timeout or server outage: keep the session and let this request fail.
        // Only a definite rejection (bad/revoked token, no refresh token) signs the user out.
        const isTransient =
          axios.isAxiosError(refreshError) &&
          (!refreshError.response ||
            refreshError.response.status >= AppConstants.HTTP.SERVER_ERROR);
        if (!isTransient) await forceLogout();
      }
    }
    return Promise.reject(error);
  },
);

// Named export required by Orval mutator
export const axiosInstance = <T>(config: AxiosRequestConfig): Promise<T> => {
  return client(config).then(({ data }) => data);
};
