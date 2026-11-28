import { useEffect, useState } from 'react'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { Download, FileDown, Receipt, RefreshCw, Search, X } from 'lucide-react'
import AppLayout from '../components/AppLayout'
import { EmptyState, Feedback, Pagination, Panel, SectionHeading } from '../components/ui'
import { downloadSaleReceipt, getEmployees, getSaleDetails, getSales } from '../api'
import { downloadCsv } from '../exportCsv'
import type { SaleListItem } from '../types'

/** Formatea un valor como pesos colombianos sin decimales. */
const money = (value: number) => new Intl.NumberFormat('es-CO', { style: 'currency', currency: 'COP', maximumFractionDigits: 0 }).format(value)
/** Fecha y hora cortas de una venta (ej. "17/11/26, 9:40 p. m."). */
const dateTime = (value: string) => new Intl.DateTimeFormat('es-CO', { dateStyle: 'short', timeStyle: 'short' }).format(new Date(value))
/** Nombre en español de cada medio de pago. */
const paymentLabel = (method: string) => ({ Cash: 'Efectivo', Nequi: 'Nequi', Daviplata: 'Daviplata', Card: 'Tarjeta', BankTransfer: 'Transferencia', Other: 'Otro' } as Record<string, string>)[method] ?? method
/** Fecha local AAAA-MM-DD de hace `days` días. */
const daysAgo = (days: number) => { const date = new Date(); date.setDate(date.getDate() - days); return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}` }
/** Fecha local AAAA-MM-DD de hace `months` meses (mismo día). */
const monthsAgo = (months: number) => { const date = new Date(); date.setMonth(date.getMonth() - months); date.setDate(date.getDate() + 1); return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}` }

/** Períodos rápidos del filtro: hoy, semana, mes y 3, 6 y 12 meses hacia atrás. */
const presets: Array<{ key: string; label: string; range: () => [string, string] }> = [
  { key: 'today', label: 'Hoy', range: () => [daysAgo(0), daysAgo(0)] },
  { key: '7d', label: 'Última semana', range: () => [daysAgo(6), daysAgo(0)] },
  { key: '1m', label: 'Último mes', range: () => [monthsAgo(1), daysAgo(0)] },
  { key: '3m', label: '3 meses', range: () => [monthsAgo(3), daysAgo(0)] },
  { key: '6m', label: '6 meses', range: () => [monthsAgo(6), daysAgo(0)] },
  { key: '12m', label: '12 meses', range: () => [monthsAgo(12), daysAgo(0)] }
]

const PAGE_SIZE = 15

/**
 * Historial de ventas (solo OWNER/ADMINISTRATOR). Lista paginada en el servidor de todas las ventas cerradas
 * (barra y mesas), con filtros por período, cajero, estado y búsqueda por número de venta o cliente.
 * Cada venta se puede abrir para ver su detalle y descargar el comprobante PDF. "Exportar a Excel" descarga
 * todas las ventas que cumplen el filtro (no solo la página visible).
 */
export default function SalesHistoryPage() {
  const [[from, to], setRange] = useState<[string, string]>(() => presets[1].range())
  const [userId, setUserId] = useState('')
  const [status, setStatus] = useState('')
  const [searchInput, setSearchInput] = useState('')
  const [search, setSearch] = useState('')
  const [page, setPage] = useState(1)
  const [detailId, setDetailId] = useState<string | null>(null)
  const [exporting, setExporting] = useState(false)
  const [exportError, setExportError] = useState('')
  // La búsqueda se aplica medio segundo después de dejar de escribir, para no consultar en cada tecla.
  useEffect(() => { const timer = setTimeout(() => setSearch(searchInput), 450); return () => clearTimeout(timer) }, [searchInput])
  // Cualquier cambio de filtro vuelve a la página 1.
  useEffect(() => { setPage(1) }, [from, to, userId, status, search])
  const filters = { from, to, userId: userId || undefined, status: status || undefined, search }
  const employees = useQuery({ queryKey: ['employees'], queryFn: getEmployees })
  const query = useQuery({ queryKey: ['sales-history', filters, page], queryFn: () => getSales({ ...filters, page, pageSize: PAGE_SIZE }), enabled: Boolean(from && to && from <= to), placeholderData: keepPreviousData })
  const data = query.data
  const activePreset = presets.find(preset => { const [a, b] = preset.range(); return a === from && b === to })?.key

  /** Descarga como CSV (Excel) todas las ventas del filtro, pidiendo las páginas de 100 en 100. */
  async function exportAll() {
    setExporting(true); setExportError('')
    try {
      const all: SaleListItem[] = []
      for (let current = 1; ; current++) {
        const result = await getSales({ ...filters, page: current, pageSize: 100 })
        all.push(...result.items)
        if (all.length >= result.total || result.items.length === 0) break
      }
      downloadCsv(`ventas-${from}-a-${to}.csv`, [
        ['Venta', 'Fecha', 'Estado', 'Cajero', 'Cliente', 'Mesa', 'Productos', 'Medios de pago', 'Total'],
        ...all.map(sale => [sale.sequentialNumber, dateTime(sale.createdAt), sale.status === 'Cancelled' ? 'Anulada' : 'Completada', sale.cashierName, sale.customerName ?? '', sale.tableName ?? 'Barra', sale.itemCount, sale.paymentMethods.map(paymentLabel).join(', '), sale.total])
      ])
    } catch (error) {
      setExportError(error instanceof Error ? error.message : 'No se pudo exportar.')
    } finally {
      setExporting(false)
    }
  }

  return <AppLayout eyebrow="SUPERVISIÓN" title="Historial de ventas" actions={<><button className="secondary-button" onClick={() => void query.refetch()}><RefreshCw size={16} />Actualizar</button><button className="secondary-button" disabled={exporting || !data?.total} onClick={() => void exportAll()}><FileDown size={16} />{exporting ? 'Exportando...' : 'Exportar a Excel'}</button></>}>
    <section className="content reports-content report-stack">
      <Panel className="report-filters">
        <div className="report-toolbar">
          <div className="range-chips" role="group" aria-label="Período rápido">{presets.map(preset => <button key={preset.key} type="button" className={`range-chip ${activePreset === preset.key ? 'active' : ''}`} onClick={() => setRange(preset.range())}>{preset.label}</button>)}</div>
          <div className="date-filters"><label>Desde<input type="date" value={from} onChange={event => setRange([event.target.value, to])} /></label><label>Hasta<input type="date" value={to} onChange={event => setRange([from, event.target.value])} /></label></div>
        </div>
        <div className="sales-filters">
          <label className="list-search"><Search size={16} aria-hidden="true" /><input type="search" value={searchInput} placeholder="Buscar por número de venta (#120) o cliente" aria-label="Buscar ventas" onChange={event => setSearchInput(event.target.value)} /></label>
          <label>Cajero<select value={userId} onChange={event => setUserId(event.target.value)}><option value="">Todos</option>{(employees.data ?? []).map(user => <option key={user.id} value={user.id}>{user.fullName}</option>)}</select></label>
          <label>Estado<select value={status} onChange={event => setStatus(event.target.value)}><option value="">Todas</option><option value="Completed">Completadas</option><option value="Cancelled">Anuladas</option></select></label>
        </div>
        {from > to && <Feedback kind="error">La fecha inicial no puede ser posterior a la fecha final.</Feedback>}
        {exportError && <Feedback kind="error">{exportError}</Feedback>}
      </Panel>
      <Panel>
        <SectionHeading eyebrow="VENTAS CERRADAS" title={data ? `${data.total} ${data.total === 1 ? 'venta' : 'ventas'} · ${money(data.totalAmount)} vendido` : 'Ventas'} icon={<Receipt size={21} />} />
        {query.isLoading && <EmptyState>Cargando ventas...</EmptyState>}
        {query.isError && <Feedback kind="error">{(query.error as Error).message}</Feedback>}
        {data && data.items.length === 0 && <EmptyState>No hay ventas con estos filtros.</EmptyState>}
        {data && data.items.length > 0 && <div className="sales-table" role="table" aria-label="Historial de ventas">
          <div className="sales-row sales-head" role="row"><span>Venta</span><span>Fecha</span><span>Cajero</span><span>Cliente / mesa</span><span>Pago</span><span className="align-right">Total</span><span /></div>
          {data.items.map(sale => <div className={`sales-row ${sale.status === 'Cancelled' ? 'cancelled' : ''}`} role="row" key={sale.id}>
            <strong>#{sale.sequentialNumber}{sale.status === 'Cancelled' && <span className="sale-badge">Anulada</span>}</strong>
            <span className="muted">{dateTime(sale.createdAt)}</span>
            <span>{sale.cashierName}</span>
            <span><span className="sale-where">{sale.tableName ?? 'Barra'}</span>{sale.customerName && <span className="muted"> · {sale.customerName}</span>}</span>
            <span className="muted">{sale.paymentMethods.map(paymentLabel).join(', ')}</span>
            <strong className="align-right">{money(sale.total)}</strong>
            <span className="sales-actions"><button className="secondary-button" onClick={() => setDetailId(sale.id)}>Ver</button><button className="icon-button" title="Descargar comprobante PDF" aria-label={`Descargar comprobante de la venta ${sale.sequentialNumber}`} onClick={() => void downloadSaleReceipt(sale.id)}><Download size={16} /></button></span>
          </div>)}
        </div>}
        {data && <Pagination page={data.page} pageCount={Math.max(1, Math.ceil(data.total / data.pageSize))} pageSize={data.pageSize} total={data.total} setPage={setPage} label="ventas" />}
      </Panel>
    </section>
    {detailId && <SaleDetailModal saleId={detailId} onClose={() => setDetailId(null)} />}
  </AppLayout>
}

/** Modal con el detalle de una venta: productos, pagos, cajero, cliente, mesa y horas; permite descargar el comprobante. */
function SaleDetailModal({ saleId, onClose }: { saleId: string; onClose: () => void }) {
  const detail = useQuery({ queryKey: ['sale-detail', saleId], queryFn: () => getSaleDetails(saleId) })
  const sale = detail.data
  return <div className="modal-backdrop" role="presentation" onClick={onClose}>
    <section className="sale-detail-modal" role="dialog" aria-modal="true" aria-labelledby="sale-history-title" onClick={event => event.stopPropagation()}>
      <div className="modal-heading"><div><p className="eyebrow">DETALLE DE VENTA</p><h2 id="sale-history-title">{sale ? `Venta #${sale.sequentialNumber}` : 'Cargando...'}</h2></div><button className="modal-close" onClick={onClose} aria-label="Cerrar"><X size={20} strokeWidth={2.5} /></button></div>
      {detail.isError && <Feedback kind="error">No se pudo cargar la venta.</Feedback>}
      {sale && <>
        <div className="sale-detail-meta"><span>Fecha: {dateTime(sale.createdAt)}</span><span>Cajero: {sale.cashierName ?? 'No registrado'}</span><span>A nombre de: {sale.customerName ?? 'No registrado'}</span>{sale.tableName && <span>Mesa: {sale.tableName}</span>}{sale.billiardStartedAt && <span>Inicio: {dateTime(sale.billiardStartedAt)}</span>}{sale.billiardEndedAt && <span>Final: {dateTime(sale.billiardEndedAt)}</span>}{sale.status === 'Cancelled' && <span className="sale-badge">Anulada</span>}</div>
        <div className="sale-detail-items">{sale.items.map((item, index) => <div className="sale-detail-row" key={index}><span>{item.quantity} x {item.description}</span><strong>{money(item.subtotal)}</strong></div>)}</div>
        <div className="sale-detail-total"><span>Total</span><strong>{money(sale.total)}</strong></div>
        <div className="sale-detail-payments"><strong>Medios de pago</strong>{sale.payments.map((payment, index) => <div key={index}><span>{paymentLabel(payment.method)}</span><span>{money(payment.amount)}</span></div>)}</div>
        <div className="modal-actions"><button className="primary-button" onClick={() => void downloadSaleReceipt(sale.id)}><Download size={16} />Descargar comprobante</button></div>
      </>}
    </section>
  </div>
}
