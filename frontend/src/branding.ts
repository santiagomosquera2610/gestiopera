/** Identidad visual del negocio: nombre y logo como data URL (o null si no tiene). */
export type Branding = { name: string; logoDataUrl: string | null }

const storageKey = "billares-pos-branding"
/** Evento de ventana que se dispara cuando la marca guardada cambia. */
const brandingEvent = "billares-pos-branding-updated"
/** Marca por defecto cuando no hay nada guardado. */
const fallback: Branding = { name: "Billar POS", logoDataUrl: null }

/** Lee la marca de localStorage; si no existe o está dañada, devuelve la marca por defecto. */
export function getBranding(): Branding {
  try {
    const stored = localStorage.getItem(storageKey)
    if (!stored) return fallback
    const value = JSON.parse(stored) as Partial<Branding>
    return { name: value.name?.trim() || fallback.name, logoDataUrl: value.logoDataUrl || null }
  } catch {
    return fallback
  }
}

/** Guarda la marca en localStorage y avisa a los suscriptores con el evento de cambio. */
export function saveBranding(value: Branding) {
  localStorage.setItem(storageKey, JSON.stringify(value))
  window.dispatchEvent(new Event(brandingEvent))
}

/**
 * Suscribe `listener` a los cambios de marca.
 * @returns Función para cancelar la suscripción (útil como limpieza de useEffect).
 */
export function onBrandingChanged(listener: () => void) {
  window.addEventListener(brandingEvent, listener)
  return () => window.removeEventListener(brandingEvent, listener)
}
/**
 * Aplica la marca al documento: pone el nombre como título de la pestaña y el logo como favicon
 * (crea el `<link rel="icon">` si no existe). Sin logo usa un SVG con la letra "B".
 */
export function applyBranding(value: Branding = getBranding()) {
  document.title = value.name
  let icon = document.querySelector<HTMLLinkElement>('link[rel="icon"]')
  if (!icon) {
    icon = document.createElement("link")
    icon.rel = "icon"
    document.head.appendChild(icon)
  }
  icon.href = value.logoDataUrl || "data:image/svg+xml,<svg xmlns=%22http://www.w3.org/2000/svg%22 viewBox=%220 0 64 64%22><rect width=%2264%22 height=%2264%22 rx=%2212%22 fill=%22%231b819c%22/><text x=%2232%22 y=%2244%22 text-anchor=%22middle%22 font-size=%2236%22 fill=%22white%22>B</text></svg>"
}
