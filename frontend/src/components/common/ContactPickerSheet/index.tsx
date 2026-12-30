import React, { useCallback, useEffect, useMemo, useRef, useState } from 'react';

import { ActivityIndicator, Platform, Text, TextInput, TouchableOpacity, View } from 'react-native';

import { BottomSheetFlatList, BottomSheetModal } from '@gorhom/bottom-sheet';
import { useTranslation } from 'react-i18next';
import { useSafeAreaInsets } from 'react-native-safe-area-context';

import { AppBottomSheet } from '@components/common/AppBottomSheet';

import { colors } from '@theme/colors';

import { AppConstants } from '@constants/appConstants';
import { AddressBookIcon, CloseIcon, SearchIcon } from '@constants/svgAssets';

import type { ContactPickItem, ContactPickerSheetProps } from '../../../types/contacts.types';
import { ContactRow } from './ContactRow';
import { styles } from './styles';

export const ContactPickerSheet = ({
  visible,
  contacts,
  loading,
  onClose,
  onSelect,
}: ContactPickerSheetProps) => {
  const { t } = useTranslation();
  const insets = useSafeAreaInsets();
  const sheetRef = useRef<BottomSheetModal>(null);
  const [query, setQuery] = useState('');
  const [debouncedQuery, setDebouncedQuery] = useState('');

  useEffect(() => {
    if (visible) {
      sheetRef.current?.present();
    } else {
      sheetRef.current?.close();
      setQuery('');
      setDebouncedQuery('');
    }
  }, [visible]);

  useEffect(() => {
    const handle = setTimeout(
      () => setDebouncedQuery(query.trim()),
      AppConstants.CONTACT_PICKER.SEARCH_DEBOUNCE_MS,
    );
    return () => clearTimeout(handle);
  }, [query]);

  const filtered = useMemo(() => {
    if (!debouncedQuery) return contacts;
    const q = debouncedQuery.toLowerCase();
    return contacts.filter((c) => c.displayName.toLowerCase().includes(q) || c.phone.includes(q));
  }, [contacts, debouncedQuery]);

  const handleSelect = useCallback(
    (item: ContactPickItem) => {
      onSelect(item);
      onClose();
    },
    [onClose, onSelect],
  );

  const renderItem = useCallback(
    ({ item }: { item: ContactPickItem }) => <ContactRow item={item} onPress={handleSelect} />,
    [handleSelect],
  );

  const keyExtractor = useCallback((item: ContactPickItem) => item.id, []);

  const getItemLayout = useCallback(
    (_: ArrayLike<ContactPickItem> | null | undefined, index: number) => {
      const length = AppConstants.CONTACT_PICKER.ROW_HEIGHT;
      return { length, offset: length * index, index };
    },
    [],
  );

  const listHeader = (
    <View>
      <View style={styles.header}>
        <Text style={styles.title}>{t('clients.contactPicker.title')}</Text>
        <TouchableOpacity onPress={onClose} hitSlop={{ top: 12, bottom: 12, left: 12, right: 12 }}>
          <CloseIcon size={20} color={colors.textSecondary} />
        </TouchableOpacity>
      </View>

      <View style={styles.searchWrap}>
        <SearchIcon size={16} color={colors.textTertiary} />
        <TextInput
          style={styles.searchInput}
          value={query}
          onChangeText={setQuery}
          placeholder={t('clients.contactPicker.searchPlaceholder')}
          placeholderTextColor={colors.textTertiary}
          returnKeyType="search"
          autoCorrect={false}
        />
      </View>
    </View>
  );

  const renderEmpty = () => {
    if (loading) {
      return (
        <View style={styles.emptyWrap}>
          <ActivityIndicator color={colors.primary} />
        </View>
      );
    }
    const noContactsAtAll = contacts.length === 0;
    return (
      <View style={styles.emptyWrap}>
        <AddressBookIcon size={40} color={colors.textTertiary} />
        <Text style={styles.emptyTitle}>
          {noContactsAtAll
            ? t('clients.contactPicker.emptyTitle')
            : t('clients.contactPicker.noMatchesTitle')}
        </Text>
        {noContactsAtAll ? (
          <Text style={styles.emptySubtitle}>{t('clients.contactPicker.emptySubtitle')}</Text>
        ) : null}
      </View>
    );
  };

  return (
    <AppBottomSheet ref={sheetRef} snapPoints={['70%']}>
      <BottomSheetFlatList
        data={filtered}
        keyExtractor={keyExtractor}
        renderItem={renderItem}
        getItemLayout={getItemLayout}
        ListHeaderComponent={listHeader}
        ListEmptyComponent={renderEmpty}
        keyboardShouldPersistTaps="handled"
        contentContainerStyle={[
          styles.listContent,
          { paddingBottom: insets.bottom + 12 },
          filtered.length === 0 ? styles.listEmpty : null,
        ]}
        initialNumToRender={AppConstants.CONTACT_PICKER.INITIAL_NUM_TO_RENDER}
        maxToRenderPerBatch={AppConstants.CONTACT_PICKER.MAX_TO_RENDER_PER_BATCH}
        windowSize={AppConstants.CONTACT_PICKER.WINDOW_SIZE}
        removeClippedSubviews={Platform.OS === AppConstants.PLATFORM.OS.ANDROID}
      />
    </AppBottomSheet>
  );
};
