import type { AppCalendar } from '../types/common.types';

export const AppConstants = {
  // App identity
  APP: {
    NAME: 'HamzaTex',
    TAG: 'TEXTILE ERP',
    CURRENCY: 'Rs',
  },

  // Secure store keys (auth tokens only — non-sensitive prefs use FILES)
  SECURE_STORE: {
    ACCESS_TOKEN: 'accessToken',
    REFRESH_TOKEN: 'refreshToken',
    USER_ID: 'userId',
    ROLE_ID: 'roleId',
    USER_NAME: 'userName',
    EMAIL: 'userEmail',
    BIOMETRIC_TOKEN: 'biometricToken',
    PUSH_TOKEN: 'push_token',
    NOTIFICATIONS_PROMPTED: 'notifications_prompted',
  },

  // File-system markers (cleared on reinstall, unlike Keychain)
  FILES: {
    ONBOARDING_COMPLETED: 'onboarding_completed',
  },

  // Roles
  ROLES: {
    ADMIN: 1,
    STAFF: 2,
  },

  // Meta lookup keys — use with useMetaStore().getList() / getLookupName()
  META: {
    ORDER_STATUSES: 'orderStatuses',
    PURCHASE_STATUSES: 'purchaseStatuses',
    PAYMENT_TYPES: 'paymentTypes',
    PAYMENT_DIRECTIONS: 'paymentDirections',
    TRANS_TYPES: 'transTypes',
    TRANS_MODES: 'transModes',
    TRANS_CATEGORIES: 'transCategories',
    EXPENSE_TYPES: 'expenseTypes',
    MOVEMENT_TYPES: 'movementTypes',
    MOVEMENT_SOURCES: 'movementSources',
    CLIENT_TYPES: 'clientTypes',
    USER_ROLES: 'userRoles',
    INVOICE_STATUSES: 'invoiceStatuses',
    UNITS: 'units',
    HIJRI_MONTHS: 'hijriMonths',
  } as const,

  // Unit IDs (matches backend seeded Units table)
  UNIT: {
    METER: 1, // "m"
    KG: 2,
    PCS: 3,
    YARD: 4,
    ROLL: 5,
    BALE: 6,
    CONE: 7,
  },

  // Client type IDs (matches backend seeded ClientType table)
  CLIENT_TYPE: {
    CUSTOMER: 1,
    SUPPLIER: 2,
  },

  // Movement type IDs (matches backend seeded MovementType table)
  MOVEMENT_TYPE: {
    IN: 1,
    OUT: 2,
    ADJUSTMENT: 3,
  },

  // Movement source IDs (matches backend MovementSource: 1=Purchase, 2=Sale, 3=Manual)
  MOVEMENT_SOURCE: {
    PURCHASE: 1,
    SALE: 2,
    MANUAL: 3,
  },

  // Payment type IDs (matches backend seeded PaymentType table)
  PAYMENT_TYPE: {
    CASH: 1,
    CREDIT: 2,
  },

  // Payment direction IDs (matches backend seeded PaymentDirection table)
  PAYMENT_DIRECTION: {
    RECEIVED: 1,
    PAID: 2,
    ADJUSTMENT: 3,
  },

  // Transaction mode IDs (matches backend seeded TransMode table)
  TRANS_MODE: {
    CASH: 1,
    BANK: 2,
    CREDIT: 3,
  },

  // Transaction type IDs (matches backend seeded TransType table)
  TRANS_TYPE: {
    DEBIT: 1,
    CREDIT: 2,
  },

  // Transaction category IDs (matches backend seeded TransCategory table)
  TRANS_CATEGORY: {
    SALES: 1,
    PURCHASES: 2,
    OFFICE_EXPENSES: 3,
    HOME_EXPENSES: 4,
    CASH_IN: 5,
    CASH_OUT: 6,
    BANK_IN: 7,
    BANK_OUT: 8,
    OPENING_BALANCE: 9,
    GENERAL_EXPENSES: 10,
    ENTERTAINMENT_EXPENSES: 11,
    CARTIDGE_EXPENSES: 12,
    FOLDING_EXPENSES: 13,
    BILL_EXPENSES: 14,
    OTHER_EXPENSES: 15,
  },

  // Seeded expense type IDs (matches ExpenseType seed)
  EXPENSE_TYPE: {
    OFFICE: 1,
    HOME: 2,
    GENERAL: 3,
    ENTERTAINMENT: 4,
    CARTIDGE: 5,
    FOLDING: 6,
    BILL: 7,
    OTHER: 8,
  },

  // ExpenseTypeId → TransCategoryId (seeded ledger mapping)
  EXPENSE_TYPE_TO_TRANS_CATEGORY: {
    1: 3, // Office
    2: 4, // Home
    3: 10, // General
    4: 11, // Entertainment
    5: 12, // Cartidge
    6: 13, // Folding
    7: 14, // Bill
    8: 15, // Other
  } as Record<number, number>,

  // Order status IDs (matches backend seeded OrderStatus table)
  ORDER_STATUS: {
    PENDING: 1,
    IN_PROGRESS: 2,
    DELIVERED: 3,
    CANCELLED: 4,
  },

  // Purchase status IDs (matches backend seeded PurchaseStatus table — same values as ORDER_STATUS)
  PURCHASE_STATUS: {
    PENDING: 1,
    IN_PROGRESS: 2,
    DELIVERED: 3,
    CANCELLED: 4,
  },

  // Invoice status IDs (matches backend seeded InvoiceStatus table)
  INVOICE_STATUS: {
    DRAFT: 1,
    ISSUED: 2,
    PAID: 3,
    CANCELLED: 4,
  },

  // Client detail tabs
  CLIENT_TABS: {
    ORDERS: 'orders',
    PURCHASES: 'purchases',
    PAYMENTS: 'payments',
    INVOICES: 'invoices',
    TRANSACTIONS: 'transactions',
  },

  // Pagination
  PAGINATION: {
    DEFAULT_PAGE: 1,
    DEFAULT_PAGE_SIZE: 20,
    SEARCH_DEBOUNCE_MS: 300,
  },

  REPORTS: {
    FILTER_YEARS_COUNT: 6,
  },

  // Currency display
  CURRENCY: {
    PREFIX: 'Rs ',
  },

  // Locale
  LOCALE: {
    DATE: 'en-US' as const,
  },

  // Date format
  DATE_FORMAT: 'dd MMM, yyyy',
  DATE: {
    ISO_DATE_STRING_LENGTH: 10,
  },

  // HTTP status codes & protocol constants
  HTTP: {
    OK: 200,
    UNAUTHORIZED: 401,
    SERVER_ERROR: 500,
    TIMEOUT_MS: 20000,
    METHOD: {
      GET: 'GET',
    },
    HEADER_AUTHORIZATION: 'Authorization',
    AUTH_SCHEME: 'Bearer ',
  },

  // React Query cache behaviour
  QUERY: {
    STALE_TIME_MS: 1000 * 60 * 5,
    MAX_RETRIES: 2,
    APP_STATE_ACTIVE: 'active',
    // Writes to these paths don't change business data, so they don't invalidate the cache.
    NO_INVALIDATE_PATHS: ['/api/Auth/', '/api/Device/', '/api/Notification/', '/api/Debug/'],
  },

  // Platform identifiers & Android API levels
  PLATFORM: {
    OS: {
      IOS: 'ios',
      ANDROID: 'android',
    },
    ANDROID_API: {
      POST_NOTIFICATIONS: 33,
    },
  },

  // OTP
  OTP: {
    LENGTH: 6,
    RESEND_COOLDOWN_SECONDS: 30,
  },

  // Compact number formatting thresholds
  NUMBER: {
    THOUSAND: 1000,
    MILLION: 1000000,
    DECIMALS_COMPACT: 1,
    DECIMALS_ROUND: 0,
  },

  // Name initials
  INITIALS: {
    MAX_LENGTH: 2,
  },

  // Biometric screen pulse-ring animation
  BIOMETRIC: {
    RING_COUNT: 3,
    RING_STAGGER_DELAYS: [0, 0.4, 0.8],
    RING_DURATION_MS: 2000,
    RING_SCALE_MAX: 1.08,
    RING_OPACITY_MAX: 0.4,
    RING_OPACITY_MIN: 0.15,
  },

  // Order create/edit wizard steps
  ORDER_WIZARD: {
    STEP_CLIENT: 0,
    STEP_PRODUCTS: 1,
    STEP_REVIEW: 2,
    TOTAL_STEPS: 3,
  },

  // Purchase create/edit wizard steps
  PURCHASE_WIZARD: {
    STEP_SUPPLIER: 0,
    STEP_PRODUCTS: 1,
    STEP_REVIEW: 2,
    TOTAL_STEPS: 3,
  },

  // Product detail
  PRODUCT: {
    RECENT_MOVEMENTS: 4,
  },

  // Dashboard list previews
  DASHBOARD: {
    RECENT_ITEMS: 3,
  },

  // Skeleton loaders
  SKELETON: {
    PULSE_DURATION_MS: 700,
    PULSE_MIN_OPACITY: 0.4,
    DETAIL_PLACEHOLDER_COUNT: 6,
    LIST_PLACEHOLDER_COUNT: 5,
    CLIENT_INFO_ROWS: 4,
    CLIENT_TAB_PILLS: 4,
    CLIENT_TAB_ROWS: 3,
    DASHBOARD_STAT_CARDS: 4,
    DASHBOARD_RECENT_ORDERS: 3,
    ORDER_STAT_CARDS: 3,
    ORDER_PROGRESS_NODES: 3,
    ORDER_LINE_ITEMS: 3,
    REPORT_STAT_CARDS: 4,
    REPORT_TABLE_ROWS: 5,
    REPORT_BALANCE_ROWS: 5,
  },

  // Device contact picker (Android OOMs if all rows mount at once)
  CONTACT_PICKER: {
    MAP_CHUNK_SIZE: 250,
    ROW_HEIGHT: 65,
    INITIAL_NUM_TO_RENDER: 16,
    MAX_TO_RENDER_PER_BATCH: 12,
    WINDOW_SIZE: 7,
    SEARCH_DEBOUNCE_MS: 150,
  },

  // Client detail tab content layout
  TAB_CONTENT: {
    MIN_HEIGHT: 240,
    HEIGHT_RATIO: 0.4,
  },

  // Time constants (seconds)
  TIME: {
    MS_PER_SECOND: 1000,
    SECONDS_PER_MINUTE: 60,
    SECONDS_PER_HOUR: 3600,
    SECONDS_PER_DAY: 86400,
  },

  // Stock chart display config
  CHART: {
    Y_AXIS_LABEL_WIDTH: 40,
    HEIGHT: 120,
    SECTIONS: 5,
    INITIAL_SPACING: 14,
    END_SPACING: 8,
    DATA_POINT_RADIUS: 4,
    ANIMATION_DURATION_MS: 600,
    START_OPACITY: 0.28,
    Y_HEADROOM_EMPTY: 1.25,
    Y_HEADROOM_NORMAL: 1.12,
    FALLBACK_MAX: 4,
    X_AXIS_TEXT_NUMBER_OF_LINES: 2,
    LABELS_EXTRA_HEIGHT: 16,
  },
  DONUT: {
    SIZE: 84,
    STROKE_WIDTH: 12,
    START_ROTATION_DEGREES: -90,
  },
  HIJRI_OFFSET: {
    MIN: -2,
    MAX: 2,
  },

  // Screen names
  SCREENS: {
    AUTH: {
      WELCOME: 'Welcome',
      ONBOARDING: 'Onboarding',
      LOGIN: 'Login',
      FORGOT_PASSWORD: 'ForgotPassword',
      VERIFY_OTP: 'VerifyOtp',
      RESET_PASSWORD: 'ResetPassword',
      REGISTER: 'Register',
      VERIFY_SIGNUP_OTP: 'VerifySignupOtp',
      BIOMETRIC: 'Biometric',
      TERMS: 'Terms',
      PRIVACY: 'Privacy',
    },
    MAIN: {
      // Drawer-level routes
      DASHBOARD: 'Dashboard',
      CLIENTS_STACK: 'ClientsStack',
      ORDERS_STACK: 'OrdersStack',
      PRODUCTS_STACK: 'ProductsStack',
      PURCHASES_STACK: 'PurchasesStack',
      PAYMENTS_STACK: 'PaymentsStack',
      INVOICES_STACK: 'InvoicesStack',
      EXPENSES_STACK: 'ExpensesStack',
      STOCK_STACK: 'StockStack',
      LEDGER_STACK: 'LedgerStack',
      REPORTS_STACK: 'ReportsStack',
      USERS_STACK: 'UsersStack',
      SETTINGS_STACK: 'SettingsStack',
      SETTINGS: 'Settings',
      CHANGE_PASSWORD: 'ChangePassword',
      MORE: 'More',
      NOTIFICATION_CENTER: 'NotificationCenter',
      // Client stack
      CLIENT_LIST: 'ClientList',
      CLIENT_DETAIL: 'ClientDetail',
      CLIENT_FORM: 'ClientForm',
      // Order stack
      ORDER_LIST: 'OrderList',
      ORDER_DETAIL: 'OrderDetail',
      CREATE_ORDER: 'CreateOrder',
      EDIT_ORDER: 'EditOrder',
      // Product stack
      PRODUCT_LIST: 'ProductList',
      PRODUCT_DETAIL: 'ProductDetail',
      PRODUCT_FORM: 'ProductForm',
      // Purchase stack
      PURCHASE_LIST: 'PurchaseList',
      PURCHASE_DETAIL: 'PurchaseDetail',
      CREATE_PURCHASE: 'CreatePurchase',
      EDIT_PURCHASE: 'EditPurchase',
      // Payment stack
      PAYMENT_LIST: 'PaymentList',
      PAYMENT_DETAIL: 'PaymentDetail',
      RECORD_PAYMENT: 'RecordPayment',
      EDIT_PAYMENT: 'EditPayment',
      // Invoice stack
      INVOICE_LIST: 'InvoiceList',
      INVOICE_DETAIL: 'InvoiceDetail',
      CREATE_INVOICE: 'CreateInvoice',
      EDIT_INVOICE: 'EditInvoice',
      // Expense stack
      EXPENSE_LIST: 'ExpenseList',
      EXPENSE_DETAIL: 'ExpenseDetail',
      ADD_EXPENSE: 'AddExpense',
      EDIT_EXPENSE: 'EditExpense',
      // Stock stack
      STOCK_MOVE_LIST: 'StockMoveList',
      STOCK_MOVE_DETAIL: 'StockMoveDetail',
      ADD_STOCK_MOVE: 'AddStockMove',
      EDIT_STOCK_MOVE: 'EditStockMove',
      // Ledger stack
      TRANSACTION_LIST: 'TransactionList',
      TRANSACTION_DETAIL: 'TransactionDetail',
      // Report stack
      REPORTS_HUB: 'ReportsHub',
      PROFIT_LOSS: 'ProfitLoss',
      CLIENT_BALANCE: 'ClientBalance',
      CREDIT_DEBIT: 'CreditDebit',
      SUMMARY_REPORT: 'SummaryReport',
      CLIENT_DETAIL_REPORT: 'ClientDetailReport',
      // User stack
      USER_LIST: 'UserList',
      USER_DETAIL: 'UserDetail',
      CREATE_USER: 'CreateUser',
    },
  } as const,

  // PDF download
  PDF: {
    MIME_TYPE: 'application/pdf',
    SHARE_TITLE: 'Share invoice',
    FILE_URL_SCHEME: 'file://',
    ENCODING: {
      BASE64: 'base64' as const,
    },
    ERROR: {
      NO_APP: 'no_pdf_app',
      CANNOT_PREVIEW: 'cannot_preview',
    },
    ERROR_CODE: {
      NO_APP: 'ENOAPP',
      CANNOT_PREVIEW: 'EINVAL',
    },
    MESSAGE: {
      NOT_AUTHENTICATED: 'Not authenticated',
      DOWNLOAD_FAILED: 'Download failed',
      UNKNOWN_ERROR: 'Unknown error',
      SHARE_FAILED: 'Could not share the PDF',
    },
    PATHS: {
      CLIENT_LIST: 'Client/pdf',
      ORDER_LIST: 'Order/pdf',
      PRODUCT_LIST: 'Product/pdf',
      PURCHASE_LIST: 'Purchase/pdf',
      PAYMENT_LIST: 'Payment/pdf',
      INVOICE_LIST: 'Invoice/pdf',
      EXPENSE_LIST: 'Expense/pdf',
      STOCK_MOVEMENT_LIST: 'StockMovements/pdf',
      TRANSACTION_LIST: 'Transaction/pdf',
      USER_LIST: 'Users/pdf',
      clientDossier: (id: number) => `Client/${id}/pdf`,
      orderDossier: (id: number) => `Order/${id}/pdf`,
      productDossier: (id: number) => `Product/${id}/pdf`,
      purchaseDossier: (id: number) => `Purchase/${id}/pdf`,
      paymentDossier: (id: number) => `Payment/${id}/pdf`,
      invoiceDossier: (id: number) => `Invoice/${id}/pdf`,
      expenseDossier: (id: number) => `Expense/${id}/pdf`,
      stockMovementDossier: (id: number) => `StockMovements/${id}/pdf`,
      transactionDossier: (id: number) => `Transaction/${id}/pdf`,
      CLIENT_BALANCE_LIST: 'Report/client-balance/pdf',
      SUMMARY_REPORT: 'Report/summary/pdf',
      CLIENT_DETAIL_LIST: 'Report/client-detail/pdf',
      profitLoss: (year?: number, month?: number, calendar?: AppCalendar) => {
        const params = new URLSearchParams();
        if (calendar === 'hijri') {
          params.set('calendar', 'hijri');
        }
        if (year) {
          params.set('year', String(year));
          if (month) params.set('month', String(month));
        }
        const qs = params.toString();
        return `Report/profit-loss/pdf${qs ? `?${qs}` : ''}`;
      },
      creditDebit: (year?: number, month?: number, calendar?: AppCalendar) => {
        const params = new URLSearchParams();
        if (calendar === 'hijri') {
          params.set('calendar', 'hijri');
        }
        if (year) {
          params.set('year', String(year));
          if (month) params.set('month', String(month));
        }
        const qs = params.toString();
        return `Report/credit-debit/pdf${qs ? `?${qs}` : ''}`;
      },
      clientDetailReportDossier: (id: number) => `Report/client-detail/${id}/pdf`,
    },
    FILENAMES: {
      CLIENT_LIST: 'clients.pdf',
      ORDER_LIST: 'orders.pdf',
      PRODUCT_LIST: 'products.pdf',
      PURCHASE_LIST: 'purchases.pdf',
      PAYMENT_LIST: 'payments.pdf',
      INVOICE_LIST: 'invoices.pdf',
      EXPENSE_LIST: 'expenses.pdf',
      STOCK_MOVEMENT_LIST: 'stock-movements.pdf',
      TRANSACTION_LIST: 'transactions.pdf',
      USER_LIST: 'users.pdf',
      clientDossier: (id: number) => `client-${id}.pdf`,
      orderDossier: (id: number) => `order-${id}.pdf`,
      productDossier: (id: number) => `product-${id}.pdf`,
      purchaseDossier: (id: number) => `purchase-${id}.pdf`,
      paymentDossier: (id: number) => `payment-${id}.pdf`,
      invoiceDossier: (id: number) => `invoice-${id}.pdf`,
      expenseDossier: (id: number) => `expense-${id}.pdf`,
      stockMovementDossier: (id: number) => `stock-movement-${id}.pdf`,
      transactionDossier: (id: number) => `transaction-${id}.pdf`,
      CLIENT_BALANCE_LIST: 'client-balances.pdf',
      SUMMARY_REPORT: 'business-summary.pdf',
      CLIENT_DETAIL_LIST: 'client-detail.pdf',
      profitLoss: (year?: number, month?: number, calendar?: AppCalendar) => {
        const suffix = calendar === 'hijri' ? '-hijri' : '';
        return year
          ? `profit-loss-${month ? `${month}-` : ''}${year}${suffix}.pdf`
          : `profit-loss${suffix}.pdf`;
      },
      creditDebit: (year?: number, month?: number, calendar?: AppCalendar) => {
        const suffix = calendar === 'hijri' ? '-hijri' : '';
        return year
          ? `credit-debit-${month ? `${month}-` : ''}${year}${suffix}.pdf`
          : `credit-debit${suffix}.pdf`;
      },
      clientDetailReportDossier: (id: number) => `client-detail-${id}.pdf`,
    },
  },

  NOTIFICATION_TYPES: {
    ORDER_CREATED: 'order_created',
    ORDER_DELIVERED: 'order_delivered',
    ORDER_CANCELLED: 'order_cancelled',
    PURCHASE_DELIVERED: 'purchase_delivered',
    PAYMENT_RECEIVED: 'payment_received',
    PAYMENT_PAID: 'payment_paid',
    PAYMENT_REVERSED: 'payment_reversed',
    INVOICE_ISSUED: 'invoice_issued',
    INVOICE_OVERDUE: 'invoice_overdue',
    LOW_STOCK: 'low_stock',
    EXPENSE_APPROVED: 'expense_approved',
    ACCOUNT_DEACTIVATED: 'account_deactivated',
  },

  PUSH: {
    ANDROID_CHANNEL_ID: 'hamzatex',
    ANDROID_CHANNEL_NAME: 'HamzaTex Alerts',
    /** Status-bar icon drawable name (white alpha). Matches AndroidManifest FCM default + res/drawable ic_stat_notify. */
    ANDROID_SMALL_ICON: 'ic_stat_notify',
    ANDROID_ICON_COLOR: '#1A56DB',
  },
} as const;
