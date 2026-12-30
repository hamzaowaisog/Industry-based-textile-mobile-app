import { useCallback, useState } from 'react';

import { Alert } from 'react-native';

import { RouteProp, useNavigation, useRoute } from '@react-navigation/native';
import { NativeStackNavigationProp } from '@react-navigation/native-stack';
import { useQuery } from '@tanstack/react-query';

import { useAuthStore } from '@stores/authStore';

import i18n from '@utils/i18n';
import { showSuccess } from '@utils/toast';

import { queryKeys } from '@constants/queryKeys';

import { deleteUserAsync, fetchUserByIdAsync, setUserActiveAsync } from '../core/users';
import type { UserStackParamList } from '../types/navigation.types';
import { useRefreshOnFocus } from './useRefreshOnFocus';

export const useUserDetail = () => {
  const navigation = useNavigation<NativeStackNavigationProp<UserStackParamList>>();
  const route = useRoute<RouteProp<UserStackParamList, 'UserDetail'>>();
  const { userId } = route.params;
  const currentUserId = useAuthStore((state) => state.userId);
  const isFocused = useRefreshOnFocus(queryKeys.users.detail(userId));

  const [submitting, setSubmitting] = useState(false);

  const { data: user, isLoading } = useQuery({
    queryKey: queryKeys.users.detail(userId),
    queryFn: () => fetchUserByIdAsync(userId),
    enabled: !!userId,
    subscribed: isFocused,
  });

  const onBack = useCallback(() => navigation.goBack(), [navigation]);

  const onDelete = useCallback(() => {
    if (!user) return;
    Alert.alert(i18n.t('users.deleteTitle'), i18n.t('users.deleteMessage', { name: user.name }), [
      { text: i18n.t('common.cancel'), style: 'cancel' },
      {
        text: i18n.t('common.delete'),
        style: 'destructive',
        onPress: async () => {
          setSubmitting(true);
          const result = await deleteUserAsync(userId);
          setSubmitting(false);
          if (result.success) {
            showSuccess(i18n.t('users.deleteSuccess'), '');
            navigation.goBack();
          } else {
            Alert.alert(i18n.t('common.error'), result.error ?? i18n.t('common.errorGeneric'));
          }
        },
      },
    ]);
  }, [user, userId, navigation]);

  const onToggleActive = useCallback(
    (nextIsActive: boolean) => {
      if (!user) return;
      Alert.alert(
        nextIsActive ? i18n.t('users.activateTitle') : i18n.t('users.deactivateTitle'),
        i18n.t(nextIsActive ? 'users.activateMessage' : 'users.deactivateMessage', {
          name: user.name,
        }),
        [
          { text: i18n.t('common.cancel'), style: 'cancel' },
          {
            text: i18n.t('common.confirm'),
            onPress: async () => {
              setSubmitting(true);
              const result = await setUserActiveAsync(userId, nextIsActive);
              setSubmitting(false);
              if (result.success) {
                showSuccess(
                  nextIsActive
                    ? i18n.t('users.activateSuccess')
                    : i18n.t('users.deactivateSuccess'),
                  '',
                );
              } else {
                Alert.alert(i18n.t('common.error'), result.error ?? i18n.t('common.errorGeneric'));
              }
            },
          },
        ],
      );
    },
    [user, userId],
  );

  return {
    user: user ?? null,
    loading: isLoading,
    submitting,
    isSelf: !!currentUserId && currentUserId === userId,
    onBack,
    onDelete,
    onToggleActive,
  };
};
