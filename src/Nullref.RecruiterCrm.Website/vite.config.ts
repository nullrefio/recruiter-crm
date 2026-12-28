/// <reference types="vitest/config" />
import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5714,
    strictPort: true,
    proxy: {
      // The site talks to the API through a relative /api/v1 base URL, so the same client code
      // works behind a reverse proxy in production with no CORS negotiation.
      '/api': {
        target: process.env.VITE_API_TARGET ?? 'http://localhost:6270',
        changeOrigin: true,
      },
    },
  },
  test: {
    // Unit and component tests live beside the code as *.test.ts(x). The Playwright suite in
    // e2e/ uses *.spec.ts and is run by `npm run test:e2e`.
    include: ['src/**/*.test.{ts,tsx}'],
    environment: 'jsdom',
    globals: true,
    setupFiles: ['./src/test/setup.ts'],
    css: false,
  },
})
