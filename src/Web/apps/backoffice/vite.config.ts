import tailwindcss from '@tailwindcss/vite'
import react from '@vitejs/plugin-react'
import { fileURLToPath } from 'node:url'
import { defineConfig } from 'vite'

// Under .NET Aspire (AddViteApp) the port and the gateway URL are injected via environment variables.
const port = Number(process.env.PORT) || 5274
const gatewayUrl =
  process.env.services__gateway__https__0 ||
  process.env.services__gateway__http__0 ||
  process.env.GATEWAY_URL ||
  'http://localhost:8080'

// https://vite.dev/config/
export default defineConfig({
  plugins: [react(), tailwindcss()],
  resolve: { alias: { '@': fileURLToPath(new URL('./src', import.meta.url)) } },
  server: {
    port,
    strictPort: true,
    proxy: {
      '/api': { target: gatewayUrl, changeOrigin: true, secure: false },
      // development sign-in token endpoint (VITE_AUTH_MODE=dev)
      '/dev/token': { target: gatewayUrl, changeOrigin: true, secure: false },
    },
  },
  preview: { port },
  build: {
    chunkSizeWarningLimit: 800, // the lazily loaded AEGOV chunk (citizen-form preview) is ~750 kB
    rolldownOptions: {
      output: {
        codeSplitting: {
          groups: [
            { name: 'react', test: /node_modules.(react|react-dom|react-is|scheduler)./, priority: 10 },
            // tiny helpers shared by app code and the lazy chunks: keep them out of the lazy groups
            { name: 'vendor', test: /node_modules.(clsx|tailwind-merge|class-variance-authority|use-sync-external-store|tiny-invariant)./, priority: 5 },
            { name: 'forms', test: /node_modules.(@rjsf|ajv|ajv-formats|lodash|lodash-es|fast-uri|json-schema-traverse|jsonpointer|markdown-to-jsx)./ },
            // AEGOV web components: only the citizen-form preview (service editor) uses them
            { name: 'aegov', test: /node_modules.(@aegov|@stencil)./ },
            { name: 'charts', test: /node_modules.(recharts|d3-[a-z-]+|victory-vendor|internmap|decimal\.js-light|reselect|@reduxjs|redux)./ },
            { name: 'vendor', test: /node_modules./ },
          ],
        },
      },
    },
  },
})
