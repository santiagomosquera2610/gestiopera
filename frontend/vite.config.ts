import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'
import { VitePWA } from 'vite-plugin-pwa'

// Solo en desarrollo: entrega un service worker que se elimina a sí mismo. Si el navegador tenía registrado
// el de la versión de producción (PWA), este lo reemplaza, borra la caché, se da de baja y recarga la página,
// para que siempre se vea el código actual del servidor de desarrollo.
const devServiceWorkerCleanup = {
  name: 'dev-service-worker-cleanup',
  apply: 'serve' as const,
  configureServer(server: import('vite').ViteDevServer) {
    server.middlewares.use('/sw.js', (_req, res) => {
      res.setHeader('Content-Type', 'application/javascript')
      res.setHeader('Cache-Control', 'no-store')
      res.end(`self.addEventListener('install', () => self.skipWaiting())
self.addEventListener('activate', event => event.waitUntil((async () => {
  for (const key of await caches.keys()) await caches.delete(key)
  await self.registration.unregister()
  for (const client of await self.clients.matchAll({ type: 'window' })) client.navigate(client.url)
})()))`)
    })
  }
}

export default defineConfig({
  plugins: [
    devServiceWorkerCleanup,
    react(),
    VitePWA({
      registerType: 'autoUpdate',
      manifest: {
        name: 'Billares POS',
        short_name: 'Billares POS',
        description: 'Operación de bares y mesas de billar',
        theme_color: '#111827',
        background_color: '#f8fafc',
        display: 'standalone',
        start_url: '/'
      }
    })
  ],
  // En desarrollo, /api y /hubs se reenvían a la API (Docker en 8080), así funciona aunque el navegador tenga
  // guardada la versión de producción, que llama a la API en la misma dirección de la página.
  server: { port: 5173, proxy: { '/api': 'http://localhost:8080', '/hubs': { target: 'http://localhost:8080', ws: true } } }
})
