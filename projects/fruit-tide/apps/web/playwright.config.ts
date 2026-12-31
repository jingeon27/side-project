import { defineConfig } from '@playwright/test';

const port = 43864;
const baseURL = `http://127.0.0.1:${port}`;

export default defineConfig({
  testDir: './e2e',
  use: { baseURL },
  projects: [
    {
      name: 'touch-chromium',
      use: {
        browserName: 'chromium',
        viewport: { width: 360, height: 740 },
        isMobile: true,
        hasTouch: true,
        deviceScaleFactor: 2,
      },
    },
    {
      name: 'mouse-webkit',
      use: { browserName: 'webkit', viewport: { width: 1280, height: 800 } },
    },
  ],
  webServer: {
    command: `yarn vite preview --host 127.0.0.1 --port ${port} --strictPort`,
    url: baseURL,
    reuseExistingServer: false,
  },
});
