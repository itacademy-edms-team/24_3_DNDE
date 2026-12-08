/// <reference types="vitest/config" />
import { fileURLToPath, URL } from "node:url";
import tailwindcss from "@tailwindcss/vite";
import react from "@vitejs/plugin-react";
import { playwright } from "@vitest/browser-playwright";
import { defineConfig } from "vite";

// В dev-контейнере Vite стоит за edge-proxy.
const behindProxy = Boolean(process.env.DEV_PROXY);

export default defineConfig({
  plugins: [react(), tailwindcss()],
  resolve: {
    alias: {
      "@": fileURLToPath(new URL("./src", import.meta.url)),
    },
  },
  test: {
    // Все тесты клиента идут в реальном браузере (Playwright под капотом Vitest):
    // настоящие CSS-слои Mantine/Tailwind, layout и медиа-запросы, без jsdom-эмуляции.
    // Перед первым запуском: npx playwright install chromium.
    include: ["src/**/*.test.{ts,tsx}"],
    // Каждый тестовый файл получает стили приложения через общий setup.
    setupFiles: ["./src/test/setup.ts"],
    // По умолчанию Vitest подменяет CSS пустыми строками; в браузерном режиме
    // нужны настоящие стили Mantine/Tailwind, иначе проверки вёрстки бессмысленны.
    css: true,
    browser: {
      enabled: true,
      provider: playwright(),
      instances: [{ browser: "chromium" }],
      // Размер окна браузера, в котором будут запускаться тесты. Решение mobile-first, поэтому и параметры должны быть под мобилки.
      viewport: { width: 390, height: 844 },
    },
  },
  server: {
    host: behindProxy ? true : undefined,
    port: 5173,
    strictPort: true,
    // Vite отклоняет запросы с неизвестным заголовком Host (защита от DNS-rebinding).
    allowedHosts: ["app.recallapp.localhost"],
    hmr: behindProxy ? { clientPort: 443 } : undefined,
    // В контейнере исходники приходят bind-mount из Windows: события файловой системы
    // доходят не всегда, и Vite продолжает отдавать старые модули. Опрос надёжен,
    // node_modules Vite не опрашивает (server.watch.ignored по умолчанию).
    watch: behindProxy ? { usePolling: true, interval: 300 } : undefined,
  },
});
