import { FirebaseApp, getApp, getApps, initializeApp } from 'firebase/app'
import { getMessaging, getToken, isSupported, Messaging, onMessage, Unsubscribe } from 'firebase/messaging'

/** Configuración de Firebase tomada de las variables de entorno VITE_FIREBASE_*. */
const firebaseConfig = {
  apiKey: import.meta.env.VITE_FIREBASE_API_KEY,
  authDomain: import.meta.env.VITE_FIREBASE_AUTH_DOMAIN,
  projectId: import.meta.env.VITE_FIREBASE_PROJECT_ID,
  storageBucket: import.meta.env.VITE_FIREBASE_STORAGE_BUCKET,
  messagingSenderId: import.meta.env.VITE_FIREBASE_MESSAGING_SENDER_ID,
  appId: import.meta.env.VITE_FIREBASE_APP_ID
}

const vapidKey = import.meta.env.VITE_FIREBASE_VAPID_KEY as string | undefined

/** Indica si están todas las variables necesarias para usar Firebase Cloud Messaging (incluida la clave VAPID). */
function isConfigured() {
  return Boolean(firebaseConfig.apiKey && firebaseConfig.projectId && firebaseConfig.messagingSenderId && firebaseConfig.appId && vapidKey)
}

/** Devuelve la instancia de Messaging, inicializando la app de Firebase solo una vez; null si no está configurado. */
function getFirebaseMessaging(): Messaging | null {
  if (!isConfigured()) return null
  const app: FirebaseApp = getApps().length > 0 ? getApp() : initializeApp(firebaseConfig)
  return getMessaging(app)
}

/**
 * Pide permiso de notificaciones, registra el service worker `/firebase-messaging-sw.js`
 * (pasándole la configuración por query string) y obtiene el token FCM del navegador.
 * @returns El token, o null si no hay soporte, configuración o permiso.
 */
export async function requestPushToken(): Promise<string | null> {
  if (!isConfigured() || !('serviceWorker' in navigator) || !('Notification' in window)) return null
  if (!(await isSupported())) return null

  const permission = await Notification.requestPermission()
  if (permission !== 'granted') return null

  const workerConfig = new URLSearchParams(Object.entries(firebaseConfig).map(([key, value]) => [key, String(value)]))
  const registration = await navigator.serviceWorker.register(`/firebase-messaging-sw.js?${workerConfig.toString()}`)
  const messaging = getFirebaseMessaging()
  if (!messaging) return null
  return getToken(messaging, { vapidKey, serviceWorkerRegistration: registration })
}

/** Versión pública de `isConfigured`: permite a la UI ocultar opciones push si Firebase no está configurado. */
export function isPushConfigured() {
  return isConfigured()
}

/**
 * Escucha los mensajes push que llegan con la app en primer plano y llama a `onNotification`
 * con título y cuerpo (de `notification` o de `data`). Requiere permiso ya concedido.
 * @returns Función para dejar de escuchar, o null si no aplica.
 */
export async function listenToForegroundMessages(onNotification: (title: string, body: string) => void): Promise<Unsubscribe | null> {
  if (!isConfigured() || !('Notification' in window) || Notification.permission !== 'granted') return null
  if (!(await isSupported())) return null

  const messaging = getFirebaseMessaging()
  if (!messaging) return null

  return onMessage(messaging, payload => {
    const title = payload.notification?.title ?? payload.data?.title
    const body = payload.notification?.body ?? payload.data?.body ?? ''
    if (title) onNotification(title, body)
  })
}