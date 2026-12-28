import path from 'node:path'
import { expect, test as base, type Page } from '@playwright/test'

export const demoPassword = 'Demo-password-1'

export const accounts = {
  admin: 'morgan.hale@example.com',
  teamLead: 'dana.whitfield@example.com',
  recruiter: 'priya.raman@example.com',
  viewer: 'riley.chen@example.com',
} as const

export type Role = keyof typeof accounts
export const roles = Object.keys(accounts) as Role[]

/** Where `auth.setup.ts` saves each role's signed-in browser state. */
export const authFile = (role: Role) => path.resolve('e2e', '.auth', `${role}.json`)

export interface AppPage {
  path: string
  label: string
  heading: string
}

export const pages: Record<string, AppPage> = {
  today: { path: '/today', label: 'Today', heading: 'Today' },
  prospects: { path: '/prospects', label: 'Prospects', heading: 'Prospects' },
  sourcing: { path: '/sourcing', label: 'Sourcing', heading: 'Sourcing' },
  sequences: { path: '/sequences', label: 'Sequences', heading: 'Sequences' },
  templates: { path: '/templates', label: 'Templates', heading: 'Message templates' },
  outbox: { path: '/outbox', label: 'Outbox', heading: 'Outbox' },
  admin: { path: '/admin', label: 'Admin', heading: 'Admin' },
}

/** What each seeded role should see in the main nav (mirrors RolePermissions.cs on the server). */
export const visiblePages: Record<Role, AppPage[]> = {
  admin: Object.values(pages),
  teamLead: [
    pages.today,
    pages.prospects,
    pages.sourcing,
    pages.sequences,
    pages.templates,
    pages.outbox,
  ],
  recruiter: [pages.today, pages.prospects, pages.sourcing, pages.sequences, pages.templates],
  viewer: [pages.today, pages.prospects, pages.sequences, pages.templates, pages.outbox],
}

export const hiddenPages = (role: Role): AppPage[] =>
  Object.values(pages).filter((p) => !visiblePages[role].includes(p))

export async function signIn(page: Page, email: string): Promise<void> {
  await page.goto('/login')
  await page.getByLabel('Email').fill(email)
  await page.getByLabel('Password').fill(demoPassword)
  await page.getByRole('button', { name: 'Sign in' }).click()
  // The Main nav is also visible to signed-out visitors (How it works), so wait for a link only a
  // signed-in user gets. Every role sees Today.
  await expect(
    page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Today' }),
  ).toBeVisible()
}

export const mainNav = (page: Page) => page.getByRole('navigation', { name: 'Main' })

/** Unique text for rows a test creates, so reruns never collide and leftovers are easy to spot. */
export const stamp = (prefix: string) => `${prefix} ${Date.now().toString(36)}`

export interface Watch {
  pageErrors: string[]
  consoleErrors: string[]
  /** API responses with status >= 400, as "403 GET /api/path". */
  apiFailures: string[]
}

/**
 * Every test gets a watcher. It fails the test on an uncaught page error, a console error, or an API
 * 5xx, so a bug that does not change what the test clicks is still found. 4xx responses are only
 * recorded (some tests provoke them); the smoke tests assert on `apiFailures` directly.
 */
export const test = base.extend<{ watch: Watch }>({
  watch: [
    async ({ page }, use) => {
      const watch: Watch = { pageErrors: [], consoleErrors: [], apiFailures: [] }
      page.on('pageerror', (e) => watch.pageErrors.push(e.message))
      page.on('console', (m) => {
        if (m.type() === 'error' && !m.text().startsWith('Failed to load resource')) {
          watch.consoleErrors.push(m.text())
        }
      })
      page.on('response', (r) => {
        const url = new URL(r.url())
        if (url.pathname.startsWith('/api/') && r.status() >= 400) {
          watch.apiFailures.push(`${r.status()} ${r.request().method()} ${url.pathname}`)
        }
      })
      await use(watch)
      expect(watch.pageErrors, 'uncaught errors in the page').toEqual([])
      expect(watch.consoleErrors, 'console errors').toEqual([])
      expect(
        watch.apiFailures.filter((f) => f.startsWith('5')),
        'API server errors (5xx)',
      ).toEqual([])
    },
    { auto: true },
  ],
})

export { expect }
export type { Page } from '@playwright/test'
