import React from 'react';

import { Text, View } from 'react-native';

import { useTranslation } from 'react-i18next';

import { AppButton } from '@components/common/AppButton';

import type { CrashFallbackProps } from '../../../../types/common.types';
import { styles } from './styles';

export const CrashFallback = ({ onRestart }: CrashFallbackProps) => {
  const { t } = useTranslation();

  return (
    <View style={styles.container}>
      <Text style={styles.title}>{t('common.crashTitle')}</Text>
      <Text style={styles.body}>{t('common.crashBody')}</Text>
      <AppButton label={t('common.crashRestart')} onPress={onRestart} fullWidth />
    </View>
  );
};
