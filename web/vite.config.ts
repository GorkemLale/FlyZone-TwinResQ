/// <reference types="vitest/config" />
import { fileURLToPath } from 'node:url';
import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';
import { assistantInDev } from './dev/assistant.ts';

// The app imports the shared catalog from ../data/parts, outside web/.
export default defineConfig({
  plugins: [react(), assistantInDev()],
  server: { fs: { allow: ['..'] } },
  // Minifying drops the licence notices that React and others ask for; this file carries them.
  build: { license: { fileName: 'licences.txt' } },
  test: {
    environment: 'jsdom',
    setupFiles: ['./src/test/setup.ts'],
    include: ['src/**/*.test.{ts,tsx}', 'netlify/**/*.test.ts', 'worker/**/*.test.ts'],
    // Measured with a tool that is not part of the project, see docs/SETUP.md.
    coverage: {
      include: ['src/**/*.{ts,tsx}', 'netlify/functions/**/*.ts', 'worker/**/*.ts'],
      exclude: ['**/*.test.*', 'src/test/**', 'worker/runtime.fake.ts'],
    },
    alias: { 'cloudflare:workers': fileURLToPath(new URL('./worker/runtime.fake.ts', import.meta.url)) },
  },
});
