import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';
import { fileURLToPath } from 'node:url';

// RIFTWORLD_STDB_CSP_SOURCE_ALIAS_V1
const spacetimedbSource = fileURLToPath(
  new URL('./vendor/spacetimedb-csp-2.17.0/src/index.ts', import.meta.url)
);

export default defineConfig({
  plugins: [react()],
  resolve: {
    alias: [
      { find: /^spacetimedb$/, replacement: spacetimedbSource },
    ],
  },
  server: { host: '127.0.0.1', port: 4174, strictPort: true },
  build: { outDir: 'dist', emptyOutDir: true },
});
