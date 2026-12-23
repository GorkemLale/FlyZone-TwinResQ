/// <reference types="vitest/config" />
import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';
import { assistantInDev } from './dev/assistant.ts';

// The app imports the shared catalog from ../data/parts, outside web/.
export default defineConfig({
  plugins: [react(), assistantInDev()],
  server: { fs: { allow: ['..'] } },
  test: {
    environment: 'jsdom',
    setupFiles: ['./src/test/setup.ts'],
    include: ['src/**/*.test.{ts,tsx}', 'netlify/**/*.test.ts'],
  },
});
