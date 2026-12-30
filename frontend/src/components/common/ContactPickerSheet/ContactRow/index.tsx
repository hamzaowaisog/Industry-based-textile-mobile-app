import React from 'react';

import { Text, TouchableOpacity, View } from 'react-native';

import { AppAvatar } from '@components/common/AppAvatar';
import { AppBadge } from '@components/common/AppBadge';

import { getInitials } from '@utils/helpers/textHelpers';

import { colors } from '@theme/colors';

import type { ContactRowProps } from '../../../../types/contacts.types';
import { styles } from './styles';

export const ContactRow = React.memo(({ item, onPress }: ContactRowProps) => (
  <TouchableOpacity style={styles.row} onPress={() => onPress(item)} activeOpacity={0.7}>
    <AppAvatar label={getInitials(item.displayName)} size={40} />
    <View style={styles.rowInfo}>
      <Text style={styles.rowName} numberOfLines={1}>
        {item.displayName}
      </Text>
      <View style={styles.rowPhoneWrap}>
        <Text style={styles.rowPhone} numberOfLines={1}>
          {item.phone}
        </Text>
        {item.phoneLabel ? (
          <AppBadge
            label={item.phoneLabel}
            bg={colors.bgAlt}
            fg={colors.textSecondary}
            size="sm"
          />
        ) : null}
      </View>
    </View>
  </TouchableOpacity>
));
