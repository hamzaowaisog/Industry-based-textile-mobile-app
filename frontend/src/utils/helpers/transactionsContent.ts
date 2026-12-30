import type { ComponentType } from 'react';

import { colors } from '@theme/colors';

import { AppConstants } from '@constants/appConstants';
import {
  CreditCardIcon,
  ReceiptIcon,
  ShoppingBagIcon,
  TruckIcon,
  WalletIcon,
} from '@constants/svgAssets';

import type { IconProps } from '../../types/icon.types';

const {
  SALES,
  PURCHASES,
  OFFICE_EXPENSES,
  HOME_EXPENSES,
  CASH_IN,
  CASH_OUT,
  BANK_IN,
  BANK_OUT,
  OPENING_BALANCE,
  GENERAL_EXPENSES,
  ENTERTAINMENT_EXPENSES,
  CARTIDGE_EXPENSES,
  FOLDING_EXPENSES,
  BILL_EXPENSES,
  OTHER_EXPENSES,
} = AppConstants.TRANS_CATEGORY;

export const TRANS_CATEGORY_ICONS: Record<number, ComponentType<IconProps>> = {
  [SALES]: ShoppingBagIcon,
  [PURCHASES]: TruckIcon,
  [OFFICE_EXPENSES]: ReceiptIcon,
  [HOME_EXPENSES]: ReceiptIcon,
  [CASH_IN]: WalletIcon,
  [CASH_OUT]: WalletIcon,
  [BANK_IN]: CreditCardIcon,
  [BANK_OUT]: CreditCardIcon,
  [OPENING_BALANCE]: WalletIcon,
  [GENERAL_EXPENSES]: ReceiptIcon,
  [ENTERTAINMENT_EXPENSES]: ReceiptIcon,
  [CARTIDGE_EXPENSES]: ReceiptIcon,
  [FOLDING_EXPENSES]: ReceiptIcon,
  [BILL_EXPENSES]: ReceiptIcon,
  [OTHER_EXPENSES]: ReceiptIcon,
};

export const getTransTypeColor = (transTypeId: number): string =>
  transTypeId === AppConstants.TRANS_TYPE.CREDIT ? colors.success : colors.danger;

export const getTransTypeLightColor = (transTypeId: number): string =>
  transTypeId === AppConstants.TRANS_TYPE.CREDIT ? colors.successLight : colors.dangerLight;

export const getTransTypeSign = (transTypeId: number): string =>
  transTypeId === AppConstants.TRANS_TYPE.CREDIT ? '+' : '−';

export const TRANS_CATEGORY_FILTERS: { id: number | null; labelKey: string }[] = [
  { id: null, labelKey: 'common.all' },
  { id: OFFICE_EXPENSES, labelKey: 'transactions.categories.officeExpenses' },
  { id: HOME_EXPENSES, labelKey: 'transactions.categories.homeExpenses' },
  { id: GENERAL_EXPENSES, labelKey: 'transactions.categories.generalExpenses' },
  { id: ENTERTAINMENT_EXPENSES, labelKey: 'transactions.categories.entertainmentExpenses' },
  { id: CARTIDGE_EXPENSES, labelKey: 'transactions.categories.cartidgeExpenses' },
  { id: FOLDING_EXPENSES, labelKey: 'transactions.categories.foldingExpenses' },
  { id: BILL_EXPENSES, labelKey: 'transactions.categories.billExpenses' },
  { id: OTHER_EXPENSES, labelKey: 'transactions.categories.otherExpenses' },
  { id: CASH_IN, labelKey: 'transactions.categories.cashIn' },
  { id: CASH_OUT, labelKey: 'transactions.categories.cashOut' },
  { id: BANK_IN, labelKey: 'transactions.categories.bankIn' },
  { id: BANK_OUT, labelKey: 'transactions.categories.bankOut' },
  { id: OPENING_BALANCE, labelKey: 'transactions.categories.openingBalance' },
];
