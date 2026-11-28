import type { AuthResponse, CashShift, CashShiftHistory, DashboardResponse, ExpensePaymentMethod, SaleResponse, InventoryMovementResponse, PhysicalCountResponse, Product, PurchaseResponse, ReportResponse, AuditLogResponse, EmployeeResponse, SessionDetail, SessionResult, Table, TableKind, NotificationResponse, NotificationPreferenceResponse, SaleDetailResponse, SaleListResponse } from './types'
import { useAuthStore } from './authStore'
import type { Branding } from './branding'

/** URL base de la API (variable VITE_API_URL o localhost:5080 en desarrollo). */
const baseUrl = import.meta.env.VITE_API_URL ?? 'http://localhost:5080'

/**
 * Envoltorio de fetch para todas las llamadas JSON a la API.
 * - Envía `Content-Type: application/json` y, si hay sesión, `Authorization: Bearer <accessToken>`.
 * - Si responde 401 con token, intenta refrescar la sesión una sola vez y repite la petición
 *   (`allowRefresh = false` en el reintento para no entrar en bucle).
 * - En error lanza un `Error` con `detail` del ProblemDetails más los mensajes de validación
 *   (`errors`) sin repetir; si no hay texto, usa un mensaje genérico según 401 o el código HTTP.
 * @returns El cuerpo JSON tipado como `T`, o `undefined` si la respuesta es 204.
 */
async function request<T>(path: string, init?: RequestInit, allowRefresh = true): Promise<T> {
  const token = useAuthStore.getState().auth?.accessToken
  const response = await fetch(`${baseUrl}${path}`, {
    ...init,
    headers: {
      'Content-Type': 'application/json',
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
      ...init?.headers
    }
  })
  if (!response.ok) {
    if (response.status === 401 && token && allowRefresh) {
      const refreshed = await useAuthStore.getState().refresh()
      if (refreshed) return request(path, init, false)
    }
    const body = await response.json().catch(() => null) as { detail?: string; title?: string; errors?: Record<string, string[]> } | null
    const validationErrors = body?.errors ? Object.values(body.errors).flat().filter(Boolean) : []
    const reason = [body?.detail, ...validationErrors].filter((value, index, values): value is string => Boolean(value) && values.indexOf(value) === index).join(' ')
    throw new Error(reason || (response.status === 401 ? (token ? 'Tu sesión expiró. Inicia sesión nuevamente.' : 'El correo, la contraseña o el código del negocio no son válidos.') : `Error ${response.status}`))
  }
  if (response.status === 204) return undefined as T
  return response.json() as Promise<T>
}

/** POST /api/auth/login: inicia sesión con correo y contraseña (sin tenantSlug). Devuelve tokens y usuario. */
export const login = (email: string, password: string) =>
  request<AuthResponse>('/api/auth/login', {
    method: 'POST', body: JSON.stringify({ tenantSlug: null, email, password })
  })

/** GET /api/dashboard: resumen del día (ventas, caja esperada, mesas activas, stock bajo). */
export const getDashboard = () => request<DashboardResponse>('/api/dashboard')
/** GET /api/tenants/branding: nombre y logo del negocio. */
export const getTenantBranding = () => request<Branding>('/api/tenants/branding')
/** PUT /api/tenants/branding: guarda nombre y logo del negocio y devuelve la marca guardada. */
export const updateTenantBranding = (value: Branding) => request<Branding>('/api/tenants/branding', { method: 'PUT', body: JSON.stringify(value) })
/** GET /api/billiards/tables: lista todas las mesas (billar y bar) con su estado actual. */
export const getTables = () => request<Table[]>('/api/billiards/tables')
/** POST /api/billiards/tables: crea una mesa de billar o de bar (`kind`). Devuelve la mesa creada. */
export const createBilliardTable = (name: string, hourlyRate: number, billingIncrementMinutes: number, kind: TableKind = 'Billiard') => request<Table>('/api/billiards/tables', { method: 'POST', body: JSON.stringify({ name, hourlyRate, billingIncrementMinutes, kind }) })
/** PATCH /api/billiards/tables/{id}: actualiza nombre, tarifa por hora e incremento de cobro. */
export const updateBilliardTable = (id: string, value: { name: string; hourlyRate: number; billingIncrementMinutes: number }) => request<Table>('/api/billiards/tables/' + id, { method: 'PATCH', body: JSON.stringify(value) })
/** GET /api/products: lista el catálogo de productos (incluye inactivos; el filtro se hace en cada pantalla). */
export const getProducts = () => request<Product[]>('/api/products')
/** GET /api/billiards/sessions/{id}: detalle de la sesión/cuenta abierta con sus consumos y totales. */
export const getSession = (id: string) => request<SessionDetail>(`/api/billiards/sessions/${id}`)

/** POST /api/billiards/tables/{id}/start: abre una sesión (inicia el tiempo o abre la cuenta de bar). */
export const startTable = (id: string) => request<SessionResult>(`/api/billiards/tables/${id}/start`, { method: 'POST' })
/** POST /api/billiards/tables/{id}/pause: pausa el conteo de tiempo de una mesa de billar. */
export const pauseTable = (id: string) => request<void>(`/api/billiards/tables/${id}/pause`, { method: 'POST' })
/** POST /api/billiards/tables/{id}/resume: reanuda el tiempo de una mesa pausada. */
export const resumeTable = (id: string) => request<void>(`/api/billiards/tables/${id}/resume`, { method: 'POST' })

/** POST /api/billiards/sessions/{sessionId}/consumptions: agrega un producto a la cuenta. Devuelve el id del consumo. */
export const addConsumption = (sessionId: string, productId: string, quantity: number) => request<string>(`/api/billiards/sessions/${sessionId}/consumptions`, { method: 'POST', body: JSON.stringify({ productId, quantity }) })

/** PATCH /api/billiards/sessions/{sessionId}/consumptions/{consumptionId}: cambia la cantidad de un consumo. */
export const updateConsumption = (sessionId: string, consumptionId: string, quantity: number) => request<void>(`/api/billiards/sessions/${sessionId}/consumptions/${consumptionId}`, { method: 'PATCH', body: JSON.stringify({ quantity }) })

/** DELETE /api/billiards/sessions/{sessionId}/consumptions/{consumptionId}: quita un consumo de la cuenta. */
export const deleteConsumption = (sessionId: string, consumptionId: string) => request<void>(`/api/billiards/sessions/${sessionId}/consumptions/${consumptionId}`, { method: 'DELETE' })


/**
 * POST /api/billiards/sessions/{sessionId}/close: cierra la mesa/cuenta y registra la venta.
 * Siempre envía un único pago en efectivo ('Cash') por `amount`; el nombre vacío se manda como null.
 * @returns Resultado final de la sesión (tiempo facturado, totales y `saleId`).
 */
export const closeSession = (sessionId: string, amount: number, customerName: string) => request<SessionResult>(
  `/api/billiards/sessions/${sessionId}/close`, {
    method: 'POST',
    body: JSON.stringify({ customerName: customerName.trim() || null, payments: [{ method: 'Cash', amount }] })
  }
)



/** GET /api/cash/current: turno de caja abierto del usuario, o null si no hay. */
export const getCurrentCash = () => request<CashShift | null>('/api/cash/current');
/** GET /api/cash/history: turnos de caja ya cerrados con su diferencia. */
export const getCashHistory = () => request<CashShiftHistory[]>('/api/cash/history');
/** POST /api/cash/open: abre un turno de caja con el efectivo inicial. */
export const openCashShift = (openingCash: number) => request<unknown>('/api/cash/open', { method: 'POST', body: JSON.stringify({ openingCash }) });
/** POST /api/cash/current/close: cierra el turno actual con el efectivo contado. */
export const closeCashShift = (countedCash: number) => request<unknown>('/api/cash/current/close', { method: 'POST', body: JSON.stringify({ countedCash }) });
/** POST /api/cash/expenses: registra un gasto (salida de dinero) con su medio de pago y categoría. */
export const createExpense = (amount: number, paymentMethod: ExpensePaymentMethod, category: string, description: string) => request<unknown>('/api/cash/expenses', { method: 'POST', body: JSON.stringify({ amount, paymentMethod, category, description }) });




/** GET /api/sales/{id}: detalle completo de una venta (ítems, pagos, mesa y tiempos). */
/** GET /api/sales — Historial de ventas con filtros (fechas, cajero, estado, búsqueda) y paginación del servidor. Solo administradores. */
export const getSales = (filters: { from: string; to: string; userId?: string; status?: string; search?: string; page: number; pageSize: number }) => {
  const params = new URLSearchParams({ from: filters.from, to: filters.to, page: String(filters.page), pageSize: String(filters.pageSize) })
  if (filters.userId) params.set('userId', filters.userId)
  if (filters.status) params.set('status', filters.status)
  if (filters.search?.trim()) params.set('search', filters.search.trim())
  return request<SaleListResponse>('/api/sales?' + params.toString())
}

export const getSaleDetails = (id: string) => request<SaleDetailResponse>("/api/sales/" + id)

/**
 * POST /api/sales: registra una venta de barra con sus ítems, descuento y un único pago
 * por `amount` con el medio indicado. Devuelve la venta creada (número consecutivo, total).
 */
export const createSale = (items: Array<{ productId: string; quantity: number }>, discount: number, method: string, amount: number, customerName: string) => request<SaleResponse>('/api/sales', { method: 'POST', body: JSON.stringify({ items, discount, customerName: customerName.trim() || null, notes: null, payments: [{ method, amount }] }) })

/** POST /api/products: crea un producto (SKU vacío se envía como null, sin categoría). Devuelve el producto. */
export const createProduct = (name: string, sku: string, unitCost: number, salePrice: number, minimumStock: number, criticalStock: number) => request<Product>('/api/products', { method: 'POST', body: JSON.stringify({ name, sku: sku || null, categoryId: null, unitCost, salePrice, minimumStock, criticalStock }) })
/** POST /api/products/{id}/deactivate: desactiva el producto (deja de venderse, conserva historial). */
export const deactivateProduct = (id: string) => request<void>('/api/products/' + id + '/deactivate', { method: 'POST' })
/** PATCH /api/products/{id}: actualiza datos, costo, precio y umbrales de stock. Devuelve el producto. */
export const updateProduct = (id: string, value: { name: string; sku: string; unitCost: number; salePrice: number; minimumStock: number; criticalStock: number }) => request<Product>('/api/products/' + id, { method: 'PATCH', body: JSON.stringify(value) })
/** POST /api/inventory/{id}/adjust: movimiento de tipo 'Adjustment' (positivo entra, negativo sale) con motivo. */
export const adjustInventory = (id: string, quantity: number, notes: string) => request<unknown>('/api/inventory/' + id + '/adjust', { method: 'POST', body: JSON.stringify({ quantity, movementType: 'Adjustment', unitCost: null, notes }) })

/** POST /api/purchases: registra una compra con fecha de hoy; proveedor y factura vacíos van como null. */
export const createPurchase = (supplier: string, invoiceReference: string, items: Array<{ productId: string; quantity: number; unitCost: number }>) => request<PurchaseResponse>('/api/purchases', { method: 'POST', body: JSON.stringify({ supplier: supplier || null, invoiceReference: invoiceReference || null, purchaseDate: new Date().toISOString().slice(0, 10), items }) })

/** GET /api/inventory/movements: historial de movimientos de inventario. */
export const getInventoryMovements = () => request<InventoryMovementResponse[]>('/api/inventory/movements')
/** POST /api/inventory/physical-counts: confirma un conteo físico; el backend ajusta las diferencias. */
export const confirmPhysicalCount = (items: Array<{ productId: string; physicalQuantity: number }>) => request<PhysicalCountResponse>('/api/inventory/physical-counts', { method: 'POST', body: JSON.stringify({ items }) })
/** GET /api/reports?from&to: métricas del rango (fechas YYYY-MM-DD) y del período anterior equivalente. */
export const getReport = (from: string, to: string) => request<ReportResponse>('/api/reports?from=' + from + '&to=' + to)
/** GET /api/users: lista los empleados del negocio. */
export const getEmployees = () => request<EmployeeResponse[]>('/api/users')
/** POST /api/users: crea un empleado con contraseña y rol. Devuelve el empleado creado. */
export const createEmployee = (email: string, fullName: string, password: string, role: string) => request<EmployeeResponse>('/api/users', { method: 'POST', body: JSON.stringify({ email, fullName, password, role }) })
/** PATCH /api/users/{id}/role: cambia el rol de un empleado. */
export const changeEmployeeRole = (id: string, role: string) => request<EmployeeResponse>('/api/users/' + id + '/role', { method: 'PATCH', body: JSON.stringify({ role }) })
/** PATCH /api/users/{id}/status: activa o desactiva el acceso de un empleado. */
/** PATCH /api/users/{id} — Edita nombre, correo y (si se envía) contraseña de un empleado. Devuelve el empleado actualizado. */
export const updateEmployee = (id: string, value: { fullName: string; email: string; newPassword: string | null }) => request<EmployeeResponse>('/api/users/' + id, { method: 'PATCH', body: JSON.stringify(value) })
export const changeEmployeeStatus = (id: string, isActive: boolean) => request<EmployeeResponse>('/api/users/' + id + '/status', { method: 'PATCH', body: JSON.stringify({ isActive }) })
/** GET /api/audit: primera página (100 registros) de la bitácora de auditoría. */
export const getAuditLogs = () => request<AuditLogResponse[]>('/api/audit?page=1&pageSize=100')
/** GET /api/notifications: hasta 100 notificaciones; con `unreadOnly` solo las no leídas. */
export const getNotifications = (unreadOnly = false) => request<NotificationResponse[]>(`/api/notifications?pageSize=100${unreadOnly ? '&unreadOnly=true' : ''}`)
/** GET /api/notification-preferences: preferencias de aviso de ventas y canales (push, WhatsApp, correo). */
export const getNotificationPreferences = () => request<NotificationPreferenceResponse>('/api/notification-preferences')
/** PUT /api/notification-preferences: guarda las preferencias de notificación y las devuelve. */
export const updateNotificationPreferences = (value: NotificationPreferenceResponse) => request<NotificationPreferenceResponse>('/api/notification-preferences', { method: 'PUT', body: JSON.stringify(value) })
/** POST /api/notifications/{id}/read: marca una notificación como leída. */
export const markNotificationRead = (id: string) => request<void>(`/api/notifications/${id}/read`, { method: 'POST' })
/** POST /api/notification-devices: registra el token FCM de este navegador (plataforma 'web'). */
export const registerNotificationDevice = (token: string, deviceId: string) => request<unknown>('/api/notification-devices', { method: 'POST', body: JSON.stringify({ token, deviceId, platform: 'web' }) })
/**
 * GET /api/sales/{saleId}/receipt: descarga el comprobante PDF de una venta y dispara
 * la descarga en el navegador. Usa fetch directo (no `request`), por lo que no refresca el token en 401.
 */
export const downloadSaleReceipt = async (saleId: string) => {
  const token = useAuthStore.getState().auth?.accessToken
  const response = await fetch(`${baseUrl}/api/sales/${saleId}/receipt`, {
    headers: token ? { Authorization: `Bearer ${token}` } : {}
  })
  if (!response.ok) {
    const body = await response.json().catch(() => null) as { detail?: string } | null
    throw new Error(body?.detail ?? `Error ${response.status}`)
  }
  const blob = await response.blob()
  const url = URL.createObjectURL(blob)
  const link = document.createElement('a')
  link.href = url
  link.download = `comprobante-venta-${saleId}.pdf`
  link.click()
  URL.revokeObjectURL(url)
}
/**
 * GET /api/reports/pdf?from&to: descarga el reporte del rango como PDF (`reporte-{from}-{to}.pdf`).
 * Igual que el comprobante, usa fetch directo sin refresco automático del token.
 */
export const downloadReportPdf = async (from: string, to: string) => {
  const token = useAuthStore.getState().auth?.accessToken
  const response = await fetch(`${baseUrl}/api/reports/pdf?from=${from}&to=${to}`, {
    headers: token ? { Authorization: `Bearer ${token}` } : {}
  })
  if (!response.ok) {
    const body = await response.json().catch(() => null) as { detail?: string } | null
    throw new Error(body?.detail ?? `Error ${response.status}`)
  }
  const blob = await response.blob()
  const url = URL.createObjectURL(blob)
  const link = document.createElement('a')
  link.href = url
  link.download = `reporte-${from}-${to}.pdf`
  link.click()
  URL.revokeObjectURL(url)
}




