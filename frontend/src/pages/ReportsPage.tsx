import { useMemo, useState, type ReactNode } from 'react'
import { useQuery } from '@tanstack/react-query'
import { Award, BarChart3, CalendarCheck, CalendarDays, Clock, FileDown, FileText, Package, Percent, Receipt, RefreshCw, Table2, TrendingUp, UserCheck } from 'lucide-react'
import AppLayout from '../components/AppLayout'
import { EmptyState, Feedback, Pagination, Panel, SectionHeading, usePagination } from '../components/ui'
import { downloadReportPdf, getReport } from '../api'
import type { ReportMetrics, ReportResponse } from '../types'
import { downloadCsv } from '../exportCsv'

/** Formatea un valor como pesos colombianos sin decimales. */
const money = (value: number) => new Intl.NumberFormat('es-CO', { style: 'currency', currency: 'COP', maximumFractionDigits: 0 }).format(value)
/** Formatea un número con hasta 2 decimales. */
const number = (value: number) => new Intl.NumberFormat('es-CO', { maximumFractionDigits: 2 }).format(value)
/** Nombres de los días indexados como `Date.getDay()` (0 = domingo). */
const weekdays = ['Domingo', 'Lunes', 'Martes', 'Miércoles', 'Jueves', 'Viernes', 'Sábado']
/** Convierte "YYYY-MM-DD" en Date local (evita el corrimiento de zona horaria de `new Date(string)`). */
const parseDay = (value: string) => { const [year, month, day] = value.split('-').map(Number); return new Date(year, month - 1, day) }
/** Etiqueta de día legible, p. ej. "lun, 3 nov". */
const dayLabel = (value: string) => new Intl.DateTimeFormat('es-CO', { weekday: 'short', day: 'numeric', month: 'short' }).format(parseDay(value))
/** Hora del día (0–23) en formato local, p. ej. "3 p. m.". */
const hourLabel = (hour: number) => new Intl.DateTimeFormat('es-CO', { hour: 'numeric' }).format(new Date(2000, 0, 1, hour))
/** Devuelve "1 venta" o "N ventas" según la cantidad. */
const plural = (count: number, singular: string, pluralForm: string) => `${count} ${count === 1 ? singular : pluralForm}`
/** Convierte horas decimales en texto "X h Y min" (omite la parte que sea cero). */
const duration = (hours: number) => { const totalMinutes = Math.round(hours * 60); const h = Math.floor(totalMinutes / 60); const m = totalMinutes % 60; return h === 0 ? `${m} min` : m === 0 ? `${h} h` : `${h} h ${m} min` }
/** Convierte una Date a "YYYY-MM-DD" usando la fecha local. */
const isoDay = (date: Date) => `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`
/** Hora compacta para el eje de la gráfica: "12a", "3p", etc. */
const shortHour = (hour: number) => `${hour % 12 === 0 ? 12 : hour % 12}${hour < 12 ? 'a' : 'p'}`
/** Día corto "3 nov", o solo el número si `withMonth` es false. */
const shortDay = (value: string, withMonth = true) => { const date = parseDay(value); return withMonth ? `${date.getDate()} ${new Intl.DateTimeFormat('es-CO', { month: 'short' }).format(date).replace('.', '')}` : String(date.getDate()) }
/** Texto compacto de un rango: un solo día, "1–7 nov" si es el mismo mes, o "28 oct – 3 nov". */
const rangeLabel = (from: string, to: string) => from === to ? shortDay(from) : from.slice(0, 7) === to.slice(0, 7) ? `${shortDay(from, false)}–${shortDay(to)}` : `${shortDay(from)} – ${shortDay(to)}`
/** Porcentaje con un decimal y signo siempre visible (+/−). */
const percent = (value: number) => new Intl.NumberFormat('es-CO', { minimumFractionDigits: 1, maximumFractionDigits: 1, signDisplay: 'always' }).format(value)
/** Devuelve el elemento con el mayor valor según `value` (el primero en caso de empate), o null si la lista está vacía. */
const maxBy = <T,>(items: T[], value: (item: T) => number) => items.reduce<T | null>((best, item) => best === null || value(item) > value(best) ? item : best, null)
/** Traduce el código del medio de pago a su nombre en español. */
const paymentLabel = (method: string) => ({ Cash: 'Efectivo', Nequi: 'Nequi', Daviplata: 'Daviplata', Card: 'Tarjeta', BankTransfer: 'Transferencia', Other: 'Otro' } as Record<string, string>)[method] ?? method

/** Atajo de período: `range()` calcula [desde, hasta] en el momento de usarlo. */
type RangePreset = { key: string; label: string; range: () => [string, string] }
/** Fecha "YYYY-MM-DD" de hace `days` días (0 = hoy). */
const daysAgo = (days: number) => { const date = new Date(); date.setDate(date.getDate() - days); return isoDay(date) }
/** Fecha de inicio para "los últimos N meses": mismo día de hace N meses más uno (ej. 12 meses = 365 días hasta hoy). */
const monthsAgo = (months: number) => { const date = new Date(); date.setMonth(date.getMonth() - months); date.setDate(date.getDate() + 1); return isoDay(date) }
/** Períodos rápidos: hoy, ayer, últimos 7 y 30 días, y mes en curso. */
const presets: RangePreset[] = [
  { key: 'today', label: 'Hoy', range: () => [daysAgo(0), daysAgo(0)] },
  { key: 'yesterday', label: 'Ayer', range: () => [daysAgo(1), daysAgo(1)] },
  { key: '7d', label: 'Última semana', range: () => [daysAgo(6), daysAgo(0)] },
  { key: '1m', label: 'Último mes', range: () => [monthsAgo(1), daysAgo(0)] },
  { key: 'month', label: 'Este mes', range: () => { const now = new Date(); return [isoDay(new Date(now.getFullYear(), now.getMonth(), 1)), daysAgo(0)] } },
  { key: '3m', label: '3 meses', range: () => [monthsAgo(3), daysAgo(0)] },
  { key: '6m', label: '6 meses', range: () => [monthsAgo(6), daysAgo(0)] },
  { key: '12m', label: '12 meses', range: () => [monthsAgo(12), daysAgo(0)] }
]

/**
 * Exporta el reporte completo a un CSV que Excel abre en español: resumen comparado con el período anterior,
 * ventas por día, productos más vendidos, ventas por hora, medios de pago, empleados y uso de mesas.
 */
function exportReportCsv(report: ReportResponse) {
  const c = report.current, p = report.previous
  const change = (cur: number, prev: number) => prev === 0 ? '' : `${((cur - prev) / Math.abs(prev) * 100).toFixed(1).replace('.', ',')}%`
  const row = (label: string, cur: number, prev: number): Array<string | number> => [label, cur, prev, change(cur, prev)]
  const products = c.salesByProduct.filter(item => item.productId !== null)
  const blank: Array<string> = []
  downloadCsv(`reporte-${report.from}-a-${report.to}.csv`, [
    ['Informe de operación', `${report.from} a ${report.to}`],
    ['Comparado con', `${report.previousFrom} a ${report.previousTo}`],
    blank,
    ['RESUMEN', 'Actual', 'Anterior', 'Variación'],
    row('Ventas brutas', c.grossSales, p.grossSales), row('Ventas de productos', c.productRevenue, p.productRevenue), row('Ventas de billar', c.billiardRevenue, p.billiardRevenue),
    row('Costo de ventas', c.costOfGoodsSold, p.costOfGoodsSold), row('Utilidad bruta', c.grossProfit, p.grossProfit), row('Gastos', c.expenses, p.expenses),
    row('Resultado operativo', c.operatingResult, p.operatingResult), row('Efectivo', c.cashPayments, p.cashPayments), row('Pagos electrónicos', c.electronicPayments, p.electronicPayments),
    row('Horas de billar', c.billiardHours, p.billiardHours), row('Ventas completadas', c.completedSales, p.completedSales), row('Ventas anuladas', c.cancelledSales, p.cancelledSales),
    blank, ['VENTAS POR DÍA', 'Total'], ...c.salesByDay.map(item => [item.date, item.amount]),
    blank, ['PRODUCTOS MÁS VENDIDOS', 'Unidades', 'Ingresos', 'Costo', 'Utilidad'], ...products.map(item => [item.productName, item.quantity, item.revenue, item.cost, item.grossProfit]),
    blank, ['VENTAS POR HORA', 'Total', 'Ventas'], ...c.salesByHour.map(item => [`${String(item.hour).padStart(2, '0')}:00`, item.amount, item.salesCount]),
    blank, ['MEDIOS DE PAGO', 'Total'], ...c.paymentBreakdown.map(item => [paymentLabel(item.method), item.amount]),
    blank, ['VENTAS POR EMPLEADO', 'Total', 'Ventas'], ...c.salesByEmployee.map(item => [item.employeeName, item.amount, item.salesCount]),
    blank, ['USO DE MESAS DE BILLAR', 'Horas', 'Sesiones'], ...c.billiardByTable.map(item => [item.tableName, item.hours, item.sessions])
  ])
}

/**
 * Reportes (solo OWNER/ADMINISTRATOR). Permite elegir un período (atajos o fechas desde/hasta,
 * por defecto últimos 7 días), lo compara contra el período anterior y permite descargar el PDF.
 * Valida que la fecha inicial no sea posterior a la final.
 */
export default function ReportsPage() {
  const [[from, to], setRange] = useState<[string, string]>(() => presets[2].range())
  const query = useQuery({ queryKey: ['reports', from, to], queryFn: () => getReport(from, to), enabled: Boolean(from && to) })
  const invalidRange = Boolean(from && to && from > to)
  // Atajo que coincide exactamente con el rango actual, para resaltarlo.
  const activePreset = presets.find(preset => { const [presetFrom, presetTo] = preset.range(); return presetFrom === from && presetTo === to })?.key

  return <AppLayout eyebrow="SUPERVISIÓN" title="Reportes" actions={<><button className="secondary-button" onClick={() => void query.refetch()}><RefreshCw size={16} />Actualizar</button><button className="secondary-button" disabled={invalidRange} onClick={() => void downloadReportPdf(from, to)}><FileText size={16} />Descargar PDF</button><button className="secondary-button" disabled={invalidRange || !query.data} onClick={() => query.data && exportReportCsv(query.data)}><FileDown size={16} />Exportar a Excel</button></>}>
    <section className="content reports-content report-stack">
      <Panel className="report-filters">
        <div className="report-toolbar">
          <div className="range-chips" role="group" aria-label="Período rápido">{presets.map(preset => <button key={preset.key} type="button" className={`range-chip ${activePreset === preset.key ? 'active' : ''}`} onClick={() => setRange(preset.range())}>{preset.label}</button>)}</div>
          <div className="date-filters"><label>Desde<input type="date" value={from} onChange={event => setRange([event.target.value, to])} /></label><label>Hasta<input type="date" value={to} onChange={event => setRange([from, event.target.value])} /></label></div>
        </div>
        {query.data && !invalidRange && <p className="report-period muted">Comparado con el período anterior: {dayLabel(query.data.previousFrom)} a {dayLabel(query.data.previousTo)}</p>}
        {invalidRange && <Feedback kind="error">La fecha inicial no puede ser posterior a la fecha final.</Feedback>}
      </Panel>
      {query.isLoading && <EmptyState>Cargando reporte...</EmptyState>}
      {query.isError && <Feedback kind="error">No se pudo cargar el reporte. Verifica el rango de fechas.</Feedback>}
      {query.data && !invalidRange && <ReportBody current={query.data.current} previous={query.data.previous} from={query.data.from} to={query.data.to} compareLabel={rangeLabel(query.data.previousFrom, query.data.previousTo)} />}
    </section>
  </AppLayout>
}

/** Pestañas de la pantalla de reportes, en orden de importancia. */
const reportTabs = [
  { key: 'resumen', label: 'Resumen' },
  { key: 'productos', label: 'Productos' },
  { key: 'mesas', label: 'Mesas y horarios' },
  { key: 'pagos', label: 'Pagos y personal' }
] as const
type ReportTab = typeof reportTabs[number]['key']

/**
 * Cuerpo del reporte. Arriba, siempre visibles, los 6 números principales comparados con el período anterior.
 * Debajo, pestañas para no tener una página larga: Resumen (gráfica de ventas + indicadores clave),
 * Productos (ranking completo con paginación), Mesas y horarios, y Pagos y personal.
 */
function ReportBody({ current, previous, from, to, compareLabel }: { current: ReportMetrics; previous: ReportMetrics; from: string; to: string; compareLabel: string }) {
  const [tab, setTab] = useState<ReportTab>('resumen')
  const products = soldProducts(current)
  const productsPage = usePagination(products, 10)
  const tablesPage = usePagination(current.billiardByTable, 8)
  const employeesPage = usePagination(current.salesByEmployee, 8)
  const topRevenue = Math.max(0, ...products.map(item => item.revenue))
  const timeline = salesTimeline(current, from, to)
  return <>
    <div className="metric-grid report-summary"><Metric label="Ventas brutas" current={current.grossSales} previous={previous.grossSales} compareLabel={compareLabel} accent /><Metric label="Utilidad bruta" current={current.grossProfit} previous={previous.grossProfit} compareLabel={compareLabel} /><Metric label="Resultado operativo" current={current.operatingResult} previous={previous.operatingResult} compareLabel={compareLabel} /><Metric label="Costo de ventas" current={current.costOfGoodsSold} previous={previous.costOfGoodsSold} compareLabel={compareLabel} lowerIsBetter /><Metric label="Gastos" current={current.expenses} previous={previous.expenses} compareLabel={compareLabel} lowerIsBetter /><Metric label="Horas de billar" current={current.billiardHours} previous={previous.billiardHours} compareLabel={compareLabel} /></div>
    <div className="report-tabs" role="tablist" aria-label="Secciones del reporte">{reportTabs.map(item => <button key={item.key} type="button" role="tab" aria-selected={tab === item.key} className={tab === item.key ? 'report-tab active' : 'report-tab'} onClick={() => setTab(item.key)}>{item.label}</button>)}</div>
    {tab === 'resumen' && <>
      <ReportPanel title={timeline.title} icon={<BarChart3 size={21} />}>{current.salesByDay.length === 0 ? <p className="muted">Sin ventas en el período.</p> : <ColumnChart columns={timeline.columns} />}</ReportPanel>
      <KeyIndicators current={current} />
    </>}
    {tab === 'productos' && <ReportPanel title="Productos más vendidos">{products.length === 0 ? <p className="muted">Sin productos vendidos.</p> : <><BarList maxValue={topRevenue} rows={productsPage.pageItems.map(item => ({ key: item.productId ?? item.productName, label: item.productName, detail: `${plural(item.quantity, 'unidad', 'unidades')} · utilidad ${money(item.grossProfit)}`, value: item.revenue, display: money(item.revenue) }))} /><Pagination {...productsPage} label="productos" /></>}</ReportPanel>}
    {tab === 'mesas' && <div className="report-grid">
      <ReportPanel title="Ventas por hora">{current.salesByHour.length === 0 ? <p className="muted">Sin ventas.</p> : <ColumnChart columns={Array.from({ length: 24 }, (_, hour) => { const row = current.salesByHour.find(item => item.hour === hour); return { key: String(hour), label: shortHour(hour), title: `${hourLabel(hour)} – ${hourLabel((hour + 1) % 24)}: ${money(row?.amount ?? 0)} · ${plural(row?.salesCount ?? 0, 'venta', 'ventas')}`, heading: `${hourLabel(hour)} – ${hourLabel((hour + 1) % 24)}`, detail: `${money(row?.amount ?? 0)} · ${plural(row?.salesCount ?? 0, 'venta', 'ventas')}`, value: row?.amount ?? 0 } })} />}</ReportPanel>
      <ReportPanel title="Uso de mesas de billar">{current.billiardByTable.length === 0 ? <p className="muted">Sin mesas usadas.</p> : <><BarList highlightMax maxValue={Math.max(0, ...current.billiardByTable.map(item => item.hours))} rows={tablesPage.pageItems.map(item => ({ key: item.tableId, label: item.tableName, detail: plural(item.sessions, 'sesión', 'sesiones'), value: item.hours, display: duration(item.hours) }))} /><Pagination {...tablesPage} label="mesas" /></>}</ReportPanel>
    </div>}
    {tab === 'pagos' && <div className="report-grid">
      <ReportPanel title="Medios de pago">{current.paymentBreakdown.length === 0 ? <p className="muted">Sin pagos en el período.</p> : <BarList rows={current.paymentBreakdown.map(item => ({ key: item.method, label: paymentLabel(item.method), value: item.amount, display: money(item.amount) }))} />}<div className="dashboard-secondary"><span>Efectivo</span><strong>{money(current.cashPayments)}</strong></div><div className="dashboard-secondary"><span>Electrónico</span><strong>{money(current.electronicPayments)}</strong></div></ReportPanel>
      <ReportPanel title="Ventas por empleado">{current.salesByEmployee.length === 0 ? <p className="muted">Sin ventas.</p> : <div className="dashboard-list">{employeesPage.pageItems.map(item => <div className="dashboard-row" key={item.userId}><div><strong>{item.employeeName}</strong><span className="muted">{plural(item.salesCount, 'venta', 'ventas')}</span></div><strong>{money(item.amount)}</strong></div>)}</div>}<Pagination {...employeesPage} label="empleados" /></ReportPanel>
    </div>}
  </>
}

/** Filas de ventas por producto que corresponden a un producto real (descarta las de `productId` null). */
function soldProducts(current: ReportMetrics) { return current.salesByProduct.filter(item => item.productId !== null) }

/**
 * Indicadores clave del período: mejor día, mejor día de la semana (sumando ventas por weekday),
 * hora pico, productos destacados por ingresos/cantidad/utilidad, mesa más usada,
 * ticket promedio, empleado destacado y margen bruto.
 */
function KeyIndicators({ current }: { current: ReportMetrics }) {
  const products = soldProducts(current)
  const bestDay = maxBy(current.salesByDay, item => item.amount)
  const weekdayTotals = current.salesByDay.reduce<number[]>((totals, item) => { totals[parseDay(item.date).getDay()] += item.amount; return totals }, Array(7).fill(0))
  const bestWeekday = current.salesByDay.length === 0 ? null : weekdayTotals.indexOf(Math.max(...weekdayTotals))
  const peakHour = maxBy(current.salesByHour, item => item.amount)
  const topRevenue = maxBy(products, item => item.revenue)
  const topQuantity = maxBy(products, item => item.quantity)
  const topProfit = maxBy(products, item => item.grossProfit)
  const topTable = maxBy(current.billiardByTable, item => item.hours)
  const topEmployee = maxBy(current.salesByEmployee, item => item.amount)
  const empty = 'Sin datos'
  return <section className="kpi-section">
    <SectionHeading eyebrow="INDICADORES CLAVE" title="Lo más destacado del período" />
    <div className="kpi-grid">
      <Kpi icon={<CalendarCheck size={19} />} label="Mejor día en ventas" value={bestDay ? dayLabel(bestDay.date) : empty} detail={bestDay ? money(bestDay.amount) : undefined} accent />
      <Kpi icon={<CalendarDays size={19} />} label="Mejor día de la semana" value={bestWeekday === null ? empty : weekdays[bestWeekday]} detail={bestWeekday === null ? undefined : money(weekdayTotals[bestWeekday])} />
      <Kpi icon={<Clock size={19} />} label="Hora pico" value={peakHour ? `${hourLabel(peakHour.hour)} – ${hourLabel((peakHour.hour + 1) % 24)}` : empty} detail={peakHour ? `${money(peakHour.amount)} · ${plural(peakHour.salesCount, 'venta', 'ventas')}` : undefined} />
      <Kpi icon={<Award size={19} />} label="Producto estrella (ingresos)" value={topRevenue?.productName ?? empty} detail={topRevenue ? money(topRevenue.revenue) : undefined} accent />
      <Kpi icon={<Package size={19} />} label="Producto más vendido" value={topQuantity?.productName ?? empty} detail={topQuantity ? plural(topQuantity.quantity, 'unidad', 'unidades') : undefined} />
      <Kpi icon={<TrendingUp size={19} />} label="Producto más rentable" value={topProfit?.productName ?? empty} detail={topProfit ? `${money(topProfit.grossProfit)} de utilidad` : undefined} />
      <Kpi icon={<Table2 size={19} />} label="Mesa más usada" value={topTable?.tableName ?? empty} detail={topTable ? `${duration(topTable.hours)} · ${plural(topTable.sessions, 'sesión', 'sesiones')}` : undefined} />
      <Kpi icon={<Receipt size={19} />} label="Ticket promedio" value={current.completedSales === 0 ? empty : money(current.grossSales / current.completedSales)} detail={plural(current.completedSales, 'venta completada', 'ventas completadas')} />
      <Kpi icon={<UserCheck size={19} />} label="Empleado destacado" value={topEmployee?.employeeName ?? empty} detail={topEmployee ? `${money(topEmployee.amount)} · ${plural(topEmployee.salesCount, 'venta', 'ventas')}` : undefined} />
      <Kpi icon={<Percent size={19} />} label="Margen bruto" value={current.grossSales === 0 ? empty : `${new Intl.NumberFormat('es-CO', { minimumFractionDigits: 1, maximumFractionDigits: 1 }).format(current.grossProfit / current.grossSales * 100)}%`} detail={`Utilidad ${money(current.grossProfit)}`} />
    </div>
  </section>
}

/** Tarjeta de indicador con ícono, etiqueta, valor principal y detalle opcional. */
function Kpi({ icon, label, value, detail, accent }: { icon: ReactNode; label: string; value: string; detail?: string; accent?: boolean }) {
  return <article className={`metric-card kpi-card ${accent ? 'accent' : ''}`}><span className="metric-icon">{icon}</span><span className="muted">{label}</span><strong title={value}>{value}</strong>{detail && <small className="muted">{detail}</small>}</article>
}

/**
 * Lista de barras horizontales proporcionales al mayor valor (mínimo 2 % de ancho para que se vean).
 * Con `highlightMax` resalta la fila con el valor máximo.
 */
function BarList({ rows, highlightMax, maxValue }: { rows: Array<{ key: string; label: string; detail?: string; value: number; display: string }>; highlightMax?: boolean; maxValue?: number }) {
  // maxValue permite que varias páginas de una misma lista usen la misma escala de barras.
  const max = maxValue ?? Math.max(0, ...rows.map(row => row.value))
  return <div className="bar-list">{rows.map(row => <div className={`bar-row ${highlightMax && row.value === max && max > 0 ? 'best' : ''}`} key={row.key}>
    <div className="bar-labels"><span><strong>{row.label}</strong>{row.detail && <span className="muted"> · {row.detail}</span>}</span><strong>{row.display}</strong></div>
    <div className="bar-track"><span style={{ width: `${max > 0 ? Math.max(2, row.value / max * 100) : 0}%` }} /></div>
  </div>)}</div>
}

/**
 * Arma las columnas de "Ventas por día" rellenando con 0 los días sin ventas entre `from` y `to`.
 * Si el rango supera 62 días, usa solo los días que tienen ventas. La etiqueta muestra el mes
 * en la primera columna y en cada día 1; en el resto solo el número del día.
 */
function dailyColumns(current: ReportMetrics, from: string, to: string) {
  const amounts = new Map(current.salesByDay.map(item => [item.date, item.amount]))
  const days: string[] = []
  for (let day = parseDay(from); isoDay(day) <= to && days.length <= 62; day.setDate(day.getDate() + 1)) days.push(isoDay(day))
  const keys = days.length > 62 ? current.salesByDay.map(item => item.date) : days
  return keys.map((date, index) => ({ key: date, label: index === 0 || date.endsWith('-01') ? new Intl.DateTimeFormat('es-CO', { day: 'numeric', month: 'short' }).format(parseDay(date)).replace(' de ', ' ').replace('.', '') : String(parseDay(date).getDate()), title: `${dayLabel(date)}: ${money(amounts.get(date) ?? 0)}`, heading: dayLabel(date), detail: money(amounts.get(date) ?? 0), value: amounts.get(date) ?? 0 }))
}

/** Lunes de la semana a la que pertenece una fecha (las semanas van de lunes a domingo). */
function mondayOf(date: Date) { const monday = new Date(date); monday.setDate(monday.getDate() - (monday.getDay() + 6) % 7); return monday }

/**
 * Columnas para la gráfica de ventas según el largo del período, para que nunca queden demasiadas barras:
 * hasta 31 días una columna por día; hasta ~6 meses una por semana (lunes a domingo); más largo, una por mes.
 * Los días, semanas o meses sin ventas aparecen en cero para que se vean los huecos.
 */
function salesTimeline(current: ReportMetrics, from: string, to: string) {
  const dayCount = Math.round((parseDay(to).getTime() - parseDay(from).getTime()) / 86400000) + 1
  if (dayCount <= 31) return { title: 'Ventas por día', columns: dailyColumns(current, from, to) }
  const monthly = dayCount > 186
  const bucketOf = (date: Date) => isoDay(monthly ? new Date(date.getFullYear(), date.getMonth(), 1) : mondayOf(date))
  const buckets = new Map<string, number>()
  for (let day = parseDay(from); isoDay(day) <= to; day.setDate(day.getDate() + 1)) if (!buckets.has(bucketOf(day))) buckets.set(bucketOf(day), 0)
  for (const item of current.salesByDay) { const key = bucketOf(parseDay(item.date)); if (buckets.has(key)) buckets.set(key, (buckets.get(key) ?? 0) + item.amount) }
  const columns = [...buckets.entries()].map(([key, amount]) => {
    if (monthly) {
      const month = new Intl.DateTimeFormat('es-CO', { month: 'long', year: 'numeric' }).format(parseDay(key))
      return { key, label: new Intl.DateTimeFormat('es-CO', { month: 'short' }).format(parseDay(key)).replace('.', ''), title: `${month}: ${money(amount)}`, heading: month, detail: money(amount), value: amount }
    }
    const end = new Date(parseDay(key)); end.setDate(end.getDate() + 6)
    const range = rangeLabel(key < from ? from : key, isoDay(end) > to ? to : isoDay(end))
    return { key, label: shortDay(key < from ? from : key), title: `Semana del ${range}: ${money(amount)}`, heading: `Semana del ${range}`, detail: money(amount), value: amount }
  })
  return { title: monthly ? 'Ventas por mes' : 'Ventas por semana', columns }
}

/** Alto en píxeles del área de la gráfica de columnas; se usa para ubicar el tooltip. Debe coincidir con el alto útil de `.column-plot` en styles.css. */
const plotHeight = 180

/**
 * Gráfica de columnas verticales. Al pasar el mouse, enfocar o tocar una columna muestra un tooltip
 * con su encabezado y detalle (ajustado a los bordes). Resalta la columna máxima, reduce las etiquetas
 * del eje cuando hay más de 16 columnas e indica el máximo debajo.
 */
function ColumnChart({ columns }: { columns: Array<{ key: string; label: string; title: string; heading: string; detail: string; value: number }> }) {
  const [active, setActive] = useState<number | null>(null)
  const max = Math.max(0, ...columns.map(column => column.value))
  const labelEvery = columns.length <= 16 ? 1 : Math.ceil(columns.length / 12)
  /** Alto de la columna en % del máximo (mínimo 3 % si el valor es mayor que cero). */
  const height = (value: number) => max > 0 && value > 0 ? Math.max(3, value / max * 100) : 0
  const hovered = active === null ? null : columns[active]
  return <div className="column-chart">
    <div className="column-plot" onMouseLeave={() => setActive(null)}>
      {columns.map((column, index) => <button type="button" className={`column ${column.value === max && max > 0 ? 'best' : ''} ${active === index ? 'active' : ''}`} key={column.key} aria-label={column.title} onMouseEnter={() => setActive(index)} onFocus={() => setActive(index)} onBlur={() => setActive(null)} onClick={() => setActive(current => current === index ? null : index)}><span style={{ height: `${height(column.value)}%` }} /></button>)}
      {hovered && active !== null && <div className="column-tooltip" role="status" style={{ left: `${(active + 0.5) / columns.length * 100}%`, bottom: `${height(hovered.value) / 100 * plotHeight + 8}px`, transform: `translateX(${active < columns.length * 0.15 ? '-15%' : active > columns.length * 0.85 ? '-85%' : '-50%'})` }}><span>{hovered.heading}</span><strong>{hovered.detail}</strong></div>}
    </div>
    <div className="column-axis">{columns.map((column, index) => <span key={column.key}>{index % labelEvery === 0 ? column.label : ''}</span>)}</div>
    {max > 0 && <p className="column-caption muted">★ Máximo: {columns.find(column => column.value === max)?.title}</p>}
  </div>
}

/** Panel con título (e ícono opcional) que envuelve cada bloque del reporte. */
function ReportPanel({ title, icon, children }: { title: string; icon?: ReactNode; children: ReactNode }) { return <Panel className="dashboard-panel"><SectionHeading title={title} icon={icon} />{children}</Panel> }
/**
 * Tarjeta de métrica con variación porcentual vs. el período anterior (verde si mejora, rojo si empeora;
 * `lowerIsBetter` invierte el criterio para costos y gastos). Si el anterior es 0 no calcula porcentaje.
 * "Horas de billar" se muestra como número; el resto como dinero.
 */
function Metric({ label, current, previous, compareLabel, accent, lowerIsBetter }: { label: string; current: number; previous: number; compareLabel: string; accent?: boolean; lowerIsBetter?: boolean }) {
  const change = previous === 0 ? null : ((current - previous) / Math.abs(previous)) * 100
  const good = change !== null && (lowerIsBetter ? change <= 0 : change >= 0)
  const comparison = change !== null ? `${percent(change)}% vs. ${compareLabel}`
    : current === 0 ? `Igual que ${compareLabel}`
    : `Sin datos en ${compareLabel}`
  return <article className={`metric-card ${accent ? 'accent' : ''}`}><span className="muted">{label}</span><strong>{label === 'Horas de billar' ? number(current) : money(current)}</strong><small className={change === null ? 'muted' : good ? 'stock-ok' : 'stock-critical'}>{comparison}</small></article>
}