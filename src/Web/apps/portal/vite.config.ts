import tailwindcss from '@tailwindcss/vite'
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// Under .NET Aspire (AddViteApp) the port and the gateway URL are injected via environment variables.
const port = Number(process.env.PORT) || 5273
const gatewayUrl =
  process.env.services__gateway__https__0 ||
  process.env.services__gateway__http__0 ||
  process.env.GATEWAY_URL ||
  'http://localhost:8080'

// https://vite.dev/config/
export default defineConfig({
  plugins: [react(), tailwindcss()],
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
    chunkSizeWarningLimit: 700,
    rolldownOptions: {
      output: {
        codeSplitting: {
          groups: [
            // JSON-Schema forms engine: only the apply / correct / application pages load it.
            { name: 'forms', priority: 10, test: /node_modules.(@rjsf|ajv|ajv-formats|lodash|lodash-es|fast-uri|json-schema-traverse|fast-deep-equal|jsonpointer|markdown-to-jsx|nanoid|react-is)./ },
            // AEGOV form controls (form field pulls in every control it can wrap): forms and catalogue filters only.
            { name: 'aegov-forms', priority: 12, test: /@aegov[\/]designsystem[\/]dist[\/]components[\/]aegov-(form-field|datepicker|fileupload|select|select-option|checkbox|checkbox-group|radio|radio-group|range|textarea|otp|toggle)\.js/ },
            // Framework core shared by every route (long-term cacheable).
            { name: 'react', priority: 20, test: /node_modules[\/](react|react-dom|scheduler|react-router|cookie|set-cookie-parser)[\/]/ },
            { name: 'platform', priority: 15, test: /node_modules[\/](i18next|react-i18next|oidc-client-ts|react-oidc-context|jwt-decode|html-parse-stringify|void-elements)[\/]/ },
            // Everything else (AEGOV web components, Phosphor icons) is left to automatic splitting, so each
            // AEGOV component ships with the routes that use it (date picker / file upload / select only on forms)
            // instead of one 2 MB vendor chunk downloaded up front.
          ],
        },
      },
    },
  },
})
