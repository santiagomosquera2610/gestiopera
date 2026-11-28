/** Estado de una mesa: libre, en uso o con el tiempo pausado (solo billar). */
export type TableStatus = 'Available' | 'Occupied' | 'Paused'
/** Tipo de mesa: 'Billiard' cobra tiempo por hora; 'Regular' es mesa de bar que solo acumula consumos. */
export type TableKind = 'Billiard' | 'Regular'

/**
 * Mesa con su estado actual. `startedAtUtc`, `totalPausedSeconds` y `pausedAtUtc` permiten
 * calcular el tiempo transcurrido en el cliente; `consumptionTotal` es lo consumido en la sesión activa.
 */
export interface Table {
  id: string
  name: string
  hourlyRate: number
  billingIncrementMinutes: number
  status: TableStatus
  activeSessionId: string | null
  startedAtUtc: string | null
  totalPausedSeconds: number
  pausedAtUtc: string | null
  kind: TableKind
  consumptionTotal: number
}

/**
 * Resumen de una sesión de mesa. `billedMinutes` son los minutos redondeados al incremento de cobro,
 * `billiardCharge` el valor del tiempo y `total` = tiempo + consumos. `saleId` existe al cerrarla.
 */
export interface SessionResult {
  sessionId: string
  tableId: string
  status: 'Active' | 'Closed'
  elapsedSeconds: number
  billedMinutes: number
  billiardCharge: number
  consumptionTotal: number
  total: number
  saleId: string | null
  startedAtUtc: string
  endedAtUtc: string | null
}


/** Producto del catálogo. `minimumStock` marca stock bajo y `criticalStock` stock crítico. */
export interface Product {
  id: string
  name: string
  sku?: string | null
  categoryId?: string | null
  salePrice: number
  averageCost: number
  currentStock: number
  minimumStock: number
  criticalStock: number
  isActive: boolean
}

/** Producto cargado a una cuenta de mesa. `descriptionSnapshot` es el nombre del producto al momento de agregarlo. */
export interface Consumption {
  id: string
  productId: string
  descriptionSnapshot: string
  quantity: number
  unitPrice: number
  subtotal: number
}

/** Sesión de mesa con la lista de consumos (lo que muestra el modal de cuenta). */
export interface SessionDetail extends SessionResult {
  consumptions: Consumption[]
}


/** Medios de pago aceptados (se usan también para las ventas). */
export type ExpensePaymentMethod = 'Cash' | 'Nequi' | 'Daviplata' | 'Card' | 'BankTransfer' | 'Other';

/** Turno de caja abierto. `expectedCash` es el efectivo que debería haber según inicial, ventas y gastos en efectivo. */
export interface CashShift {
  id: string
  userId: string
  openedAt: string
  closedAt: string | null
  openingCash: number
  cashSales: number
  cashExpenses: number
  expectedCash: number
  status: 'Open' | 'Closed'
}

/** Turno de caja cerrado con el efectivo contado y su `difference` frente al esperado (null si no aplica). */
export interface CashShiftHistory {
  id: string
  userId: string
  openedAt: string
  closedAt: string | null
  openingCash: number
  cashSales: number
  cashExpenses: number
  expectedCash: number
  countedCash: number | null
  difference: number | null
  status: 'Closed'
}

/** Respuesta de login/refresh: tokens JWT y datos del usuario con sus roles. */
export interface AuthResponse {
  accessToken: string
  refreshToken: string
  user: { id: string; fullName: string; email: string; roles: string[] }
}



/** Datos del resumen del día: ventas, caja esperada, mesas activas, stock bajo y ventas recientes. */
export interface DashboardResponse {
  businessDate: string
  grossSales: number
  productRevenue: number
  billiardRevenue: number
  expenses: number
  expectedCash: number
  activeTables: number
  totalTables: number
  lowStockProducts: number
  paymentBreakdown: Array<{ method: string; amount: number }>
  recentSales: Array<{ id: string; sequentialNumber: number; createdAt: string; total: number; status: string; userId: string; billiardTableName: string | null; billiardMinutes: number | null; billiardAmount: number | null }>
  lowStockItems: Array<{ id: string; name: string; currentStock: number; minimumStock: number; criticalStock: number }>
}
/** Venta recién creada (respuesta de POST /api/sales). */
export interface SaleResponse { id: string; sequentialNumber: number; subtotal: number; discount: number; total: number; status: string; itemCount: number }

/** Compra registrada (respuesta de POST /api/purchases). */
export interface PurchaseResponse { id: string; purchaseDate: string; total: number; itemCount: number }

/** Movimiento de inventario. `quantity` es positiva para entradas y negativa para salidas. */
export interface InventoryMovementResponse { id: string; productId: string; productName: string; movementType: string; quantity: number; unitCost: number | null; notes: string | null; createdAt: string }
/** Resultado de un conteo físico; `adjustedItemCount` son los productos que tenían diferencia. */
export interface PhysicalCountResponse { id: string; countedAt: string; itemCount: number; adjustedItemCount: number }
/**
 * Métricas de un período de reporte (ventas, costos, utilidad, gastos, pagos y desgloses).
 * En `salesByProduct` las filas con `productId` null no son productos del catálogo y la pantalla las excluye.
 */
export interface ReportMetrics {
  grossSales: number
  productRevenue: number
  billiardRevenue: number
  costOfGoodsSold: number
  grossProfit: number
  expenses: number
  operatingResult: number
  cashPayments: number
  electronicPayments: number
  billiardHours: number
  completedSales: number
  cancelledSales: number
  paymentBreakdown: Array<{ method: string; amount: number }>
  salesByDay: Array<{ date: string; amount: number }>
  salesByEmployee: Array<{ userId: string; employeeName: string; amount: number; salesCount: number }>
  salesByProduct: Array<{ productId: string | null; productName: string; quantity: number; revenue: number; cost: number; grossProfit: number }>
  salesByHour: Array<{ hour: number; amount: number; salesCount: number }>
  billiardByTable: Array<{ tableId: string; tableName: string; hours: number; sessions: number }>
}
/** Reporte del rango pedido (`current`) y del período anterior de igual duración (`previous`). */
export interface ReportResponse {
  from: string
  to: string
  previousFrom: string
  previousTo: string
  current: ReportMetrics
  previous: ReportMetrics
}export interface EmployeeResponse { id: string; email: string; fullName: string; roles: string[]; isActive: boolean; createdAt: string }
/** Registro de auditoría con valores anteriores/nuevos en JSON. */
export interface AuditLogResponse { id: string; userId: string | null; action: string; entityType: string; entityId: string | null; oldValuesJson: string | null; newValuesJson: string | null; ipAddress: string | null; createdAt: string }
/** Notificación de la bandeja. `referenceType`/`referenceId` apuntan a la entidad relacionada (p. ej. una venta); `readAt` null = no leída. */
export interface NotificationResponse { id: string; channel: string; type: string; status: string; title: string; body: string; referenceType: string | null; referenceId: string | null; createdAt: string; sentAt: string | null; readAt: string | null }

/** Preferencias de aviso de ventas: nunca, todas o solo las que superen `saleNotificationAmount`, y canales activos. */
export interface NotificationPreferenceResponse { saleNotificationMode: 'Never' | 'AllSales' | 'AboveAmount'; saleNotificationAmount: number; pushEnabled: boolean; whatsAppEnabled: boolean; whatsAppPhoneNumber: string | null; emailAddress: string | null }

/** Detalle completo de una venta. `billiardStartedAt`/`billiardEndedAt` solo vienen si la venta salió de una mesa. */
/** Fila del historial de ventas (GET /api/sales): incluye cajero, cliente, mesa y medios de pago usados. */
export interface SaleListItem {
  id: string
  sequentialNumber: number
  createdAt: string
  status: 'Completed' | 'Cancelled' | string
  total: number
  cashierName: string
  customerName: string | null
  /** Nombre de la mesa si la venta salió del cierre de una mesa; null si fue venta de barra. */
  tableName: string | null
  itemCount: number
  paymentMethods: string[]
}

/** Página del historial de ventas; `totalAmount` es lo vendido (solo completadas) en todo el filtro, no solo en la página. */
export interface SaleListResponse { items: SaleListItem[]; total: number; page: number; pageSize: number; totalAmount: number }

export interface SaleDetailResponse {
  id: string
  sequentialNumber: number
  createdAt: string
  status: string
  subtotal: number
  discount: number
  total: number
  cashierName: string | null
  customerName: string | null
  tableName: string | null
  billiardMinutes: number | null
  items: Array<{ description: string; quantity: number; unitPrice: number; subtotal: number; itemType: string }>
  payments: Array<{ method: string; amount: number }>
  billiardStartedAt: string | null
  billiardEndedAt: string | null
}
