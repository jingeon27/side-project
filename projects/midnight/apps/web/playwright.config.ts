import { defineConfig } from '@playwright/test';

const baseURL = 'http://127.0.0.1:4179';

export default defineConfig({
  testDir: './e2e',
  use: { baseURL },
  webServer: { command: 'yarn preview', url: baseURL, reuseExistingServer: false },
});
