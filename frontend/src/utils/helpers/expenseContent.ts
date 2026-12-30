import { colors } from '@theme/colors';

import { AppConstants } from '@constants/appConstants';

export const EXPENSE_CATEGORY_COLORS: string[] = [
  colors.primary,
  colors.warning,
  colors.success,
  colors.violet,
  colors.danger,
  colors.purple,
];

export const EXPENSE_CATEGORY_LIGHT_COLORS: string[] = [
  colors.primaryLight,
  colors.warningLight,
  colors.successLight,
  colors.violetLight,
  colors.dangerLight,
  colors.violetLight,
];

export const getExpenseCategoryColor = (expenseTypeId: number): string => {
  if (expenseTypeId === AppConstants.EXPENSE_TYPE.OFFICE) return EXPENSE_CATEGORY_COLORS[0];
  if (expenseTypeId === AppConstants.EXPENSE_TYPE.HOME) return EXPENSE_CATEGORY_COLORS[1];
  if (expenseTypeId <= 0) return EXPENSE_CATEGORY_COLORS[0];
  return EXPENSE_CATEGORY_COLORS[(expenseTypeId + 1) % EXPENSE_CATEGORY_COLORS.length];
};

export const getExpenseCategoryLightColor = (expenseTypeId: number): string => {
  if (expenseTypeId === AppConstants.EXPENSE_TYPE.OFFICE) return EXPENSE_CATEGORY_LIGHT_COLORS[0];
  if (expenseTypeId === AppConstants.EXPENSE_TYPE.HOME) return EXPENSE_CATEGORY_LIGHT_COLORS[1];
  if (expenseTypeId <= 0) return EXPENSE_CATEGORY_LIGHT_COLORS[0];
  return EXPENSE_CATEGORY_LIGHT_COLORS[(expenseTypeId + 1) % EXPENSE_CATEGORY_LIGHT_COLORS.length];
};

export const getExpenseSliceColor = (index: number): string =>
  EXPENSE_CATEGORY_COLORS[
    ((index % EXPENSE_CATEGORY_COLORS.length) + EXPENSE_CATEGORY_COLORS.length) %
      EXPENSE_CATEGORY_COLORS.length
  ];
