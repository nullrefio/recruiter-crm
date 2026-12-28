import { defineConfig, devices } from '@playwright/test'

// Runs against the real API (http://localhost:6270, seeded demo data) through the Vite dev server.
// Start the API first; see AGENTS.md. Nothing here mocks the API.
export default defineConfig({
  testDir: './e2e',
  fullyParallel: false,
  workers: 1,
  retries: 0,
  reporter: [['list']],
  use: { baseURL: 'http://localhost:5714', trace: 'retain-on-failure' },
  projects: [
    { name: 'setup', testMatch: /auth\.setup\.ts/ },
    {
      name: 'chromium',
      testIgnore: /auth\.setup\.ts/,
      dependencies: ['setup'],
      use: { ...devices['Desktop Chrome'] },
    },
  ],
  webServer: {
    command: 'npm run dev',
    url: 'http://localhost:5714',
    reuseExistingServer: true,
    timeout: 60_000,
  },
})
