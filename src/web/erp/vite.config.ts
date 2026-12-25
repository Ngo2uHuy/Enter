import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';
import tailwindcss from '@tailwindcss/vite';

// Dev/build same-origin: /api và /bff do reverse proxy/BFF phục vụ; không cấu hình CORS ở client.
// Tách vendor chunks (UXD-11) giữ entry bundle gọn và loại cảnh báo chunk > 500 kB.
export default defineConfig({
  plugins: [react(), tailwindcss()],
  server: {
    host: '127.0.0.1',
    port: 5173,
    proxy: {
      '/api': { target: 'http://127.0.0.1:5000', changeOrigin: false, xfwd: true },
      '/bff': { target: 'http://127.0.0.1:5000', changeOrigin: false, xfwd: true },
      '/mcp': { target: 'http://127.0.0.1:5000', changeOrigin: false, xfwd: true },
      '/openapi': { target: 'http://127.0.0.1:5000', changeOrigin: false, xfwd: true },
    },
  },
  build: {
    sourcemap: true,
    target: 'es2022',
    rolldownOptions: {
      output: {
        codeSplitting: {
          groups: [
            { name: 'vendor-react', test: /node_modules[\\/](react|react-dom|react-router|react-router-dom|scheduler)/ },
            { name: 'vendor-query', test: /node_modules[\\/]@tanstack/ },
            { name: 'vendor-i18n-zod', test: /node_modules[\\/](i18next|react-i18next|zod)/ },
            { name: 'vendor-icons', test: /node_modules[\\/]lucide-react/ },
          ],
        },
      },
    },
  },
});
