import { create } from 'zustand'
import type { AuthResponse } from './types'

/**
 * Estado global de autenticación (Zustand).
 * `auth` guarda tokens y usuario; `isHydrating` es true mientras se valida la sesión guardada al arrancar.
 */
interface AuthState {
  auth: AuthResponse | null
  isHydrating: boolean
  setAuth: (auth: AuthResponse) => void
  hydrate: () => Promise<void>
  refresh: () => Promise<boolean>
  logout: () => void
}

/** Clave de localStorage donde se persiste la sesión. */
const storageKey = 'billares-auth'
const baseUrl = import.meta.env.VITE_API_URL ?? 'http://localhost:5080'
/** Copia en memoria de la sesión leída de localStorage; solo se usa para obtener el refresh token. */
let storedAuth: AuthResponse | null = null

// Al cargar el módulo lee la sesión guardada; si el JSON está corrupto, la borra.
try {
  const value = localStorage.getItem(storageKey)
  storedAuth = value ? JSON.parse(value) as AuthResponse : null
} catch {
  localStorage.removeItem(storageKey)
}

/** Evita que `hydrate` se ejecute más de una vez (por ejemplo con StrictMode). */
let hydrationStarted = false

/**
 * Hook/store de autenticación. Arranca con `auth: null` aunque haya sesión guardada:
 * la sesión solo se restaura tras un refresh exitoso en `hydrate`.
 */
export const useAuthStore = create<AuthState>((set) => ({
  auth: null,
  isHydrating: Boolean(storedAuth?.refreshToken),
  /** Guarda la sesión recibida del login en el estado y en localStorage. */
  setAuth: (auth) => {
    localStorage.setItem(storageKey, JSON.stringify(auth))
    set({ auth, isHydrating: false })
  },
  /**
   * Restaura la sesión al iniciar la app: si hay refresh token guardado pide tokens nuevos;
   * si no, deja la sesión vacía. Siempre termina con `isHydrating: false`.
   */
  hydrate: async () => {
    if (hydrationStarted) return
    hydrationStarted = true
    if (!storedAuth?.refreshToken) {
      set({ auth: null, isHydrating: false })
      return
    }
    await useAuthStore.getState().refresh()
    set({ isHydrating: false })
  },
  /**
   * POST /api/auth/refresh con el refresh token actual (o el guardado).
   * Si funciona, guarda la nueva sesión y devuelve true; si falla, cierra la sesión y devuelve false.
   */
  refresh: async () => {
    const refreshToken = useAuthStore.getState().auth?.refreshToken ?? storedAuth?.refreshToken
    if (!refreshToken) return false
    try {
      const response = await fetch(baseUrl + '/api/auth/refresh', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ refreshToken })
      })
      if (!response.ok) throw new Error('refresh failed')
      const auth = await response.json() as AuthResponse
      localStorage.setItem(storageKey, JSON.stringify(auth))
      storedAuth = auth
      set({ auth, isHydrating: false })
      return true
    } catch {
      localStorage.removeItem(storageKey)
      storedAuth = null
      set({ auth: null, isHydrating: false })
      return false
    }
  },
  /** Cierra la sesión localmente: borra localStorage y el estado (no llama a la API). */
  logout: () => {
    localStorage.removeItem(storageKey)
    storedAuth = null
    set({ auth: null, isHydrating: false })
  }
}))