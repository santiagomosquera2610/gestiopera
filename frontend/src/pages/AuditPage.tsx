import { useMemo, useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { CalendarDays, History, RefreshCw } from 'lucide-react'
import AppLayout from '../components/AppLayout'
import { EmptyState, Feedback, Pagination, Panel, SectionHeading, usePagination } from '../components/ui'
import { getAuditLogs, getEmployees } from '../api'

/** Nombre en español de cada código de acción auditada. */
const actionLabels: Record<string, string> = {
  LOGIN: 'Inicio de sesión', USER_CREATED: 'Empleado creado', USER_ROLE_CHANGED: 'Rol de empleado cambiado', USER_ACTIVATED: 'Empleado reactivado', USER_DEACTIVATED: 'Empleado desactivado', USER_UPDATED: 'Perfil de empleado editado',
  SALE_CREATED: 'Venta registrada', SALE_CANCELLED: 'Venta anulada', PURCHASE_CREATED: 'Compra registrada', INVENTORY_ADJUSTED: 'Movimiento de inventario', PRODUCT_PRICE_CHANGED: 'Precio de producto cambiado',
  EXPENSE_CREATED: 'Gasto registrado', CASH_SHIFT_OPENED: 'Turno de caja abierto', CASH_SHIFT_CLOSED: 'Turno de caja cerrado', BILLIARD_SESSION_STARTED: 'Mesa abierta', BILLIARD_SESSION_CLOSED: 'Mesa cerrada'
}
/** Nombre en español de cada tipo de entidad afectada. */
const entityLabels: Record<string, string> = { User: 'Usuario', Sale: 'Venta', Purchase: 'Compra', InventoryMovement: 'Inventario', Product: 'Producto', Expense: 'Gasto', CashShift: 'Turno de caja', BilliardSession: 'Sesión de mesa' }
/** Hora corta (ej. "8:50 a. m."); la fecha la da el encabezado del día. */
const time = (value: string) => new Intl.DateTimeFormat('es-CO', { timeStyle: 'short' }).format(new Date(value))
/** Fecha local (AAAA-MM-DD) de un registro; sirve para agrupar y filtrar por día. */
const dayKey = (value: string) => { const date = new Date(value); return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}` }
/** Nombre legible de un día: "Hoy", "Ayer" o "martes, 4 de noviembre". */
function dayLabel(key: string) {
  const today = dayKey(new Date().toISOString())
  const yesterdayDate = new Date(); yesterdayDate.setDate(yesterdayDate.getDate() - 1)
  if (key === today) return 'Hoy'
  if (key === dayKey(yesterdayDate.toISOString())) return 'Ayer'
  const [year, month, day] = key.split('-').map(Number)
  const label = new Intl.DateTimeFormat('es-CO', { weekday: 'long', day: 'numeric', month: 'long' }).format(new Date(year, month - 1, day))
  return label.charAt(0).toUpperCase() + label.slice(1)
}

/**
 * Auditoría (solo OWNER/ADMINISTRATOR). Lista de solo lectura con los últimos 100 registros, agrupada por día
 * (encabezados "Hoy", "Ayer", "Martes, 4 de noviembre"…) y con un selector para ver un solo día.
 * Cada registro muestra la acción, quién la hizo (nombre del empleado), la entidad afectada, la hora y la IP.
 */
export default function AuditPage() {
  const query = useQuery({ queryKey: ['audit'], queryFn: getAuditLogs })
  // Empleados para mostrar el nombre de quien hizo cada acción en vez de su id.
  const employees = useQuery({ queryKey: ['employees'], queryFn: getEmployees })
  const names = useMemo(() => new Map((employees.data ?? []).map(user => [user.id, user.fullName])), [employees.data])
  const [day, setDay] = useState('all')
  const logs = query.data ?? []
  // Días con registros (más reciente primero) y cuántos registros tiene cada uno.
  const days = useMemo(() => { const counts = new Map<string, number>(); for (const item of logs) counts.set(dayKey(item.createdAt), (counts.get(dayKey(item.createdAt)) ?? 0) + 1); return [...counts.entries()].sort((a, b) => b[0].localeCompare(a[0])) }, [logs])
  const filtered = day === 'all' ? logs : logs.filter(item => dayKey(item.createdAt) === day)
  const auditPage = usePagination(filtered, 15, day)
  // Agrupa solo los registros de la página actual; si un día sigue en la página siguiente, su encabezado se repite allá.
  const groups = auditPage.pageItems.reduce<Array<{ key: string; items: typeof logs }>>((result, item) => { const key = dayKey(item.createdAt); const last = result[result.length - 1]; if (last?.key === key) last.items.push(item); else result.push({ key, items: [item] }); return result }, [])
  const dayCount = new Map(days)
  return <AppLayout eyebrow="CONTROL" title="Auditoría" actions={<button className="secondary-button" onClick={() => void query.refetch()}><RefreshCw size={16} />Actualizar</button>}><section className="content inventory-content"><Panel>
    <SectionHeading eyebrow="TRAZABILIDAD" title="Operaciones sensibles" icon={<History size={21} />} />
    <div className="audit-toolbar"><p className="muted">Los registros son inmutables y no se pueden eliminar desde la aplicación.</p><label className="audit-day-filter">Día<select value={day} onChange={event => setDay(event.target.value)}><option value="all">Todos los días ({logs.length})</option>{days.map(([key, count]) => <option key={key} value={key}>{dayLabel(key)} ({count})</option>)}</select></label></div>
    {query.isLoading ? <EmptyState>Cargando auditoría...</EmptyState> : query.isError ? <Feedback kind="error">No se pudo cargar la auditoría.</Feedback> : !logs.length ? <EmptyState>No hay registros de auditoría.</EmptyState> : <div className="audit-days">{groups.map(group => <section className="audit-day" key={group.key}>
      <h3 className="audit-day-title"><CalendarDays size={15} aria-hidden="true" />{dayLabel(group.key)}<span>{dayCount.get(group.key)} {dayCount.get(group.key) === 1 ? 'registro' : 'registros'}</span></h3>
      <div className="movement-list">{group.items.map(item => <div className="movement-row" key={item.id}><div><strong>{actionLabels[item.action] ?? item.action}</strong><span className="muted">{item.userId ? names.get(item.userId) ?? 'Usuario eliminado' : 'Sistema'} · {entityLabels[item.entityType] ?? item.entityType}</span></div><span className="muted">{time(item.createdAt)}</span><span className="muted">{item.ipAddress ?? 'IP no disponible'}</span></div>)}</div>
    </section>)}</div>}
    <Pagination {...auditPage} label="registros" />
  </Panel></section></AppLayout>
}
