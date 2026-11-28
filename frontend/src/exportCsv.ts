/**
 * Descarga un archivo CSV que Excel abre directamente en español: separador ";" y BOM UTF-8 para que
 * las tildes y la ñ se vean bien. Cada fila es un arreglo de celdas (texto o número).
 */
export function downloadCsv(fileName: string, rows: Array<Array<string | number | null | undefined>>) {
  /** Escapa una celda: entre comillas si tiene ";", comillas o saltos de línea. Los números van con coma decimal. */
  const cell = (value: string | number | null | undefined) => {
    if (value === null || value === undefined) return ''
    const text = typeof value === 'number' ? String(value).replace('.', ',') : value
    return /[";\n\r]/.test(text) ? `"${text.replace(/"/g, '""')}"` : text
  }
  const csv = '﻿' + rows.map(row => row.map(cell).join(';')).join('\r\n')
  const url = URL.createObjectURL(new Blob([csv], { type: 'text/csv;charset=utf-8' }))
  const link = document.createElement('a')
  link.href = url
  link.download = fileName
  link.click()
  URL.revokeObjectURL(url)
}
