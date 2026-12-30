import { PermissionsAndroid, Platform } from 'react-native';

import {
  AuthorizationStatus,
  getMessaging,
  getToken,
  hasPermission,
  onTokenRefresh,
  requestPermission,
} from '@react-native-firebase/messaging';
import Constants from 'expo-constants';
import * as SecureStore from 'expo-secure-store';
import { create } from 'zustand';

import {
  deviceRegister,
  deviceUnregister,
  deviceUnregisterAll,
} from '@api/generated/device/device';

import { AppConstants } from '@constants/appConstants';

import type { DeviceStore } from '../types/notifications.types';

const fcm = getMessaging();

const needsOsNotificationPermission = () =>
  Platform.OS === AppConstants.PLATFORM.OS.ANDROID &&
  Platform.Version >= AppConstants.PLATFORM.ANDROID_API.POST_NOTIFICATIONS;

export const useDeviceStore = create<DeviceStore>((set, get) => ({
  pushToken: null,
  notificationsEnabled: false,
  hasBeenPrompted: true,
  promptHydrated: false,

  hydratePromptedFlag: async () => {
    try {
      const flag = await SecureStore.getItemAsync(AppConstants.SECURE_STORE.NOTIFICATIONS_PROMPTED);
      const prompted = flag === 'true';
      if (!prompted) {
        set({ hasBeenPrompted: false, promptHydrated: true, notificationsEnabled: false });
        return;
      }

      const status = await hasPermission(fcm);
      const authorized =
        status === AuthorizationStatus.AUTHORIZED || status === AuthorizationStatus.PROVISIONAL;

      if (!authorized) {
        await SecureStore.deleteItemAsync(AppConstants.SECURE_STORE.PUSH_TOKEN);
        set({
          hasBeenPrompted: true,
          promptHydrated: true,
          pushToken: null,
          notificationsEnabled: false,
        });
        return;
      }

      const token = await getToken(fcm);
      await SecureStore.setItemAsync(AppConstants.SECURE_STORE.PUSH_TOKEN, token);
      await deviceRegister({
        pushToken: token,
        deviceType: Platform.OS,
        appVersion: Constants.expoConfig?.version ?? '1.0.0',
      });
      set({
        hasBeenPrompted: true,
        promptHydrated: true,
        pushToken: token,
        notificationsEnabled: true,
      });
    } catch (e) {
      console.log('hydratePromptedFlag ERROR >>>', e);
      set({ hasBeenPrompted: false, promptHydrated: true, notificationsEnabled: false });
    }
  },

  registerForPush: async () => {
    try {
      if (needsOsNotificationPermission()) {
        const result = await PermissionsAndroid.request(
          PermissionsAndroid.PERMISSIONS.POST_NOTIFICATIONS,
        );
        if (result !== PermissionsAndroid.RESULTS.GRANTED) {
          await SecureStore.setItemAsync(AppConstants.SECURE_STORE.NOTIFICATIONS_PROMPTED, 'true');
          set({ notificationsEnabled: false, hasBeenPrompted: true, promptHydrated: true });
          return;
        }
      }

      const status = await requestPermission(fcm);
      const authorized =
        status === AuthorizationStatus.AUTHORIZED || status === AuthorizationStatus.PROVISIONAL;

      if (!authorized) {
        await SecureStore.setItemAsync(AppConstants.SECURE_STORE.NOTIFICATIONS_PROMPTED, 'true');
        set({ notificationsEnabled: false, hasBeenPrompted: true, promptHydrated: true });
        return;
      }

      const token = await getToken(fcm);
      console.log('FCM TOKEN >>>', token);
      await SecureStore.setItemAsync(AppConstants.SECURE_STORE.PUSH_TOKEN, token);

      await deviceRegister({
        pushToken: token,
        deviceType: Platform.OS,
        appVersion: Constants.expoConfig?.version ?? '1.0.0',
      });

      onTokenRefresh(fcm, async (newToken: string) => {
        await SecureStore.setItemAsync(AppConstants.SECURE_STORE.PUSH_TOKEN, newToken);
        set({ pushToken: newToken });
        await deviceRegister({
          pushToken: newToken,
          deviceType: Platform.OS,
          appVersion: Constants.expoConfig?.version ?? '1.0.0',
        });
      });

      await SecureStore.setItemAsync(AppConstants.SECURE_STORE.NOTIFICATIONS_PROMPTED, 'true');
      set({
        pushToken: token,
        notificationsEnabled: true,
        hasBeenPrompted: true,
        promptHydrated: true,
      });
    } catch (e) {
      console.log('registerForPush ERROR >>>', e);
      set({ notificationsEnabled: false, hasBeenPrompted: false, promptHydrated: true });
    }
  },

  declineNotifications: async () => {
    await SecureStore.setItemAsync(AppConstants.SECURE_STORE.NOTIFICATIONS_PROMPTED, 'true');
    set({ notificationsEnabled: false, hasBeenPrompted: true, promptHydrated: true });
  },

  checkPermissionStatus: async () => {
    if (!get().hasBeenPrompted) return;

    try {
      const status = await hasPermission(fcm);
      const authorized =
        status === AuthorizationStatus.AUTHORIZED || status === AuthorizationStatus.PROVISIONAL;
      const { pushToken } = get();

      if (authorized && !pushToken) {
        await get().registerForPush();
      } else if (!authorized && pushToken) {
        await SecureStore.deleteItemAsync(AppConstants.SECURE_STORE.PUSH_TOKEN);
        set({ pushToken: null, notificationsEnabled: false });
      }
    } catch {
      // Silently ignore — runs on every foreground transition
    }
  },

  unregisterFromPush: async () => {
    try {
      const token = await SecureStore.getItemAsync(AppConstants.SECURE_STORE.PUSH_TOKEN);
      if (token) {
        await deviceUnregister({ pushToken: token });
        await SecureStore.deleteItemAsync(AppConstants.SECURE_STORE.PUSH_TOKEN);
      }
      set({ pushToken: null, notificationsEnabled: false });
    } catch {
      set({ pushToken: null, notificationsEnabled: false });
    }
  },

  unregisterAllDevices: async () => {
    try {
      await deviceUnregisterAll();
      await SecureStore.deleteItemAsync(AppConstants.SECURE_STORE.PUSH_TOKEN);
      set({ pushToken: null, notificationsEnabled: false });
    } catch {
      set({ pushToken: null, notificationsEnabled: false });
    }
  },
}));
