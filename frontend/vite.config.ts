import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

export default defineConfig({
  plugins: [react()],
  server: {
    port: 3000,
    proxy: {
      '/tickets': {
        target: 'https://localhost:7293',
        changeOrigin: true,
        secure: false,
      },
      '/auth': {
        target: 'https://localhost:7293',
        changeOrigin: true,
        secure: false,
      },
    },
  },
})
