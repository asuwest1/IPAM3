const path = require('path');
const { defineConfig } = require('@playwright/test');

const port = process.env.E2E_PORT || '5199';

module.exports = defineConfig({
  testDir: './specs',
  // All tests share one app and one database.
  workers: 1,
  timeout: 30_000,
  reporter: [['list'], ['html', { open: 'never' }]],
  use: {
    baseURL: `http://127.0.0.1:${port}`,
    viewport: { width: 1280, height: 900 },
    screenshot: 'only-on-failure',
  },
  projects: [
    { name: 'app', testIgnore: /lockout/ },
    // Blocks the super admin for 15 minutes, so it must come last.
    { name: 'lockout', testMatch: /lockout/, dependencies: ['app'] },
  ],
  webServer: {
    command: 'dotnet run --project ../IPAM3.E2E.Host',
    url: `http://127.0.0.1:${port}/Account/Login`,
    timeout: 120_000,
    // A fresh start also gives a fresh database.
    reuseExistingServer: false,
    stdout: 'ignore',
    stderr: 'pipe',
    env: {
      E2E_PORT: port,
      E2E_PASSWORD: 'e2e correct horse battery',
      E2E_CONTENT_ROOT: path.resolve(__dirname, '../../src/IPAM3'),
    },
  },
});
