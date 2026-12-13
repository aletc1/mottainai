import path from 'node:path';
import tailwindcss from '@tailwindcss/vite';
import react from '@vitejs/plugin-react';
import { defineConfig } from 'vitest/config';
import { VitePWA } from 'vite-plugin-pwa';

// Aspire injects the address of the Web project (resource "web") as WEB_HTTPS / WEB_HTTP through WithReference.
// The fallback is the fixed port of the Web project, so `npm run dev` also works without Aspire.
const apiTarget = process.env.WEB_HTTPS ?? process.env.WEB_HTTP ?? 'https://localhost:7443';

// Requests the SPA must never answer itself: they belong to the server.
// Keep in sync with ServerPrefixes in Mottainai.Web/Hosting/SpaHostingExtensions.cs.
const serverPaths = ['/api', '/auth', '/banking', '/mcp', '/oauth', '/.well-known', '/health', '/alive', '/openapi'];

const proxy = Object.fromEntries(
  serverPaths.map((prefix) => [
    prefix,
    {
      target: apiTarget,
      changeOrigin: true,
      // Node does not trust the .NET development certificate. Development only: the production build has no proxy.
      secure: false
    }
  ])
);

// https://vite.dev/config/
export default defineConfig({
  plugins: [
    react(),
    tailwindcss(),
    VitePWA({
      registerType: 'autoUpdate',
      includeAssets: ['favicon.svg', 'apple-touch-icon.png'],
      manifest: {
        id: '/',
        name: 'Mottainai',
        short_name: 'Mottainai',
        description: 'Family finance aggregator',
        lang: 'en',
        theme_color: '#0f172a',
        background_color: '#ffffff',
        display: 'standalone',
        orientation: 'any',
        scope: '/',
        start_url: '/',
        icons: [
          { src: 'pwa-192.png', sizes: '192x192', type: 'image/png', purpose: 'any' },
          { src: 'pwa-512.png', sizes: '512x512', type: 'image/png', purpose: 'any' },
          { src: 'pwa-maskable-512.png', sizes: '512x512', type: 'image/png', purpose: 'maskable' },
          { src: 'favicon.svg', sizes: 'any', type: 'image/svg+xml', purpose: 'any' }
        ],
        // The two places a thumb goes first; the app reads the period and holder from the address as usual.
        shortcuts: [
          {
            name: 'Explore spending',
            short_name: 'Explore',
            url: '/explore',
            icons: [{ src: 'pwa-192.png', sizes: '192x192' }]
          },
          {
            name: 'Transactions',
            short_name: 'Transactions',
            url: '/transactions',
            icons: [{ src: 'pwa-192.png', sizes: '192x192' }]
          }
        ]
      },
      workbox: {
        // Cache ONLY the application shell. Financial data must never be stored on the device:
        // there is deliberately no runtimeCaching, so /api responses are never cached.
        globPatterns: ['**/*.{js,css,html,svg,png,ico,woff2,webmanifest}'],
        runtimeCaching: [],
        navigateFallback: 'index.html',
        // Navigations to server routes must reach the server (e.g. the bank redirecting to /banking/callback),
        // not be answered with the cached shell.
        navigateFallbackDenylist: serverPaths.map((prefix) => new RegExp(`^${prefix}(/|$)`))
      }
    })
  ],
  resolve: {
    alias: {
      '@': path.resolve(import.meta.dirname, './src')
    }
  },
  test: {
    environment: 'jsdom',
    setupFiles: ['./src/test/setup.ts'],
    include: ['src/**/*.test.{ts,tsx}'],
    css: false
  },
  server: {
    port: 5273,
    strictPort: true,
    proxy
  }
});
