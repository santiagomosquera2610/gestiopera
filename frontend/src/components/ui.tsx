import { useEffect, useRef, useState, type ReactNode } from 'react'
import { ChevronLeft, ChevronRight } from 'lucide-react'

/** Props de Panel: `as` permite renderizarlo como section (por defecto) o aside. */
type PanelProps = {
  as?: 'section' | 'aside'
  className?: string
  children: ReactNode
}

/** Tarjeta/contenedor visual base (`ui-panel`) con clases adicionales opcionales. */
export function Panel({ as: Tag = 'section', className = '', children }: PanelProps) {
  return <Tag className={['ui-panel', className].filter(Boolean).join(' ')}>{children}</Tag>
}

/** Encabezado de sección con antetítulo opcional, título y a la derecha una acción (o, si no hay, un ícono). */
export function SectionHeading({ eyebrow, title, icon, action }: { eyebrow?: string; title: string; icon?: ReactNode; action?: ReactNode }) {
  return <div className="section-heading">
    <div>{eyebrow && <p className="eyebrow">{eyebrow}</p>}<h2>{title}</h2></div>
    {action ?? icon}
  </div>
}

/** Mensaje de aviso, error o éxito. Los errores usan role="alert" para lectores de pantalla. */
export function Feedback({ kind = 'notice', children }: { kind?: 'notice' | 'error' | 'success'; children: ReactNode }) {
  return <div className={kind === 'error' ? 'error-box' : kind === 'success' ? 'success-box' : 'notice'} role={kind === 'error' ? 'alert' : 'status'}>{children}</div>
}

/** Bloque para estados vacíos o de carga ("No hay...", "Cargando..."). */
export function EmptyState({ children }: { children: ReactNode }) {
  return <div className="empty-state">{children}</div>
}

/**
 * Divide una lista en páginas dentro del navegador.
 * Devuelve solo los elementos de la página actual (`pageItems`) y el estado para `<Pagination>`.
 * Si cambia `resetKey` (por ejemplo, un filtro o una búsqueda), vuelve a la página 1.
 * Si la lista se achica, la página se ajusta sola para no quedar en una página vacía.
 */
export function usePagination<T>(items: T[], pageSize: number, resetKey?: unknown) {
  const [page, setPage] = useState(1)
  useEffect(() => { setPage(1) }, [resetKey])
  const pageCount = Math.max(1, Math.ceil(items.length / pageSize))
  const current = Math.min(page, pageCount)
  const start = (current - 1) * pageSize
  return { page: current, pageCount, pageSize, total: items.length, setPage, pageItems: items.slice(start, start + pageSize) }
}

/** Números de página a mostrar: siempre la primera, la última y las vecinas de la actual; `null` = puntos suspensivos. */
function visiblePages(page: number, pageCount: number): Array<number | null> {
  const wanted = new Set([1, pageCount, page - 1, page, page + 1].filter(value => value >= 1 && value <= pageCount))
  const sorted = [...wanted].sort((a, b) => a - b)
  return sorted.flatMap((value, index) => index > 0 && value - sorted[index - 1] > 1 ? [null, value] : [value])
}

/**
 * Controles de paginación: "Mostrando 11–20 de 87" + Anterior / números / Siguiente.
 * No se muestra si todo cabe en una sola página. Al cambiar de página sube la vista al inicio del panel.
 */
export function Pagination({ page, pageCount, pageSize, total, setPage, label = 'registros' }: { page: number; pageCount: number; pageSize: number; total: number; setPage: (page: number) => void; label?: string }) {
  const ref = useRef<HTMLElement>(null)
  if (total <= pageSize) return null
  const from = (page - 1) * pageSize + 1
  const to = Math.min(total, page * pageSize)
  const go = (next: number) => {
    setPage(next)
    ref.current?.closest('.ui-panel, .dashboard-panel, section')?.scrollIntoView({ block: 'start', behavior: 'smooth' })
  }
  return <nav ref={ref} className="pagination" aria-label="Paginación">
    <span className="pagination-summary">Mostrando {from}–{to} de {total} {label}</span>
    <div className="pagination-controls">
      <button type="button" disabled={page === 1} onClick={() => go(page - 1)} aria-label="Página anterior"><ChevronLeft size={16} />Anterior</button>
      {visiblePages(page, pageCount).map((value, index) => value === null
        ? <span key={`gap-${index}`} className="pagination-gap">…</span>
        : <button type="button" key={value} className={value === page ? 'active' : ''} aria-current={value === page ? 'page' : undefined} onClick={() => go(value)}>{value}</button>)}
      <button type="button" disabled={page === pageCount} onClick={() => go(page + 1)} aria-label="Página siguiente">Siguiente<ChevronRight size={16} /></button>
    </div>
  </nav>
}
