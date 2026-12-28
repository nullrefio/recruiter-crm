import {
  accounts,
  authFile,
  expect,
  hiddenPages,
  mainNav,
  roles,
  test,
  visiblePages,
} from './fixtures'

// Every screen, as every role: it loads, has its heading, shows no error state, and the browser
// made no request the API refused. A 403 or 404 here means the UI asked for something the role may
// not have, which is a gap even when the page looks fine.
for (const role of roles) {
  test.describe(`as ${role}`, () => {
    test.use({ storageState: authFile(role) })

    for (const p of visiblePages[role]) {
      test(`${p.label} loads cleanly`, async ({ page, watch }) => {
        await page.goto(p.path)
        await expect(page.getByRole('heading', { level: 1, name: p.heading })).toBeVisible()
        await page.waitForLoadState('networkidle')
        await expect(page.getByRole('alert'), 'an error state is showing').toHaveCount(0)
        await expect(page.getByText('Loading...')).toHaveCount(0)
        expect(watch.apiFailures, 'API calls the role was refused').toEqual([])
      })
    }

    test('nav lists exactly the pages the role may use', async ({ page }) => {
      await page.goto('/today')
      const nav = mainNav(page)
      for (const p of visiblePages[role]) {
        await expect(nav.getByRole('link', { name: p.label, exact: true })).toBeVisible()
      }
      for (const p of hiddenPages(role)) {
        await expect(nav.getByRole('link', { name: p.label, exact: true })).toHaveCount(0)
      }
    })

    for (const p of hiddenPages(role)) {
      test(`${p.label} typed into the address bar is refused`, async ({ page }) => {
        await page.goto(p.path)
        await expect(page.getByText('You do not have access to this page')).toBeVisible()
        await expect(page.getByRole('heading', { level: 1, name: p.heading })).toHaveCount(0)
      })
    }

    test('header shows who is signed in and the messaging banner', async ({ page }) => {
      await page.goto('/today')
      const first = accounts[role].split('.')[0]
      await expect(page.locator('.whoami')).toContainText(new RegExp(first, 'i'))
      await expect(
        page.getByRole('status').filter({ hasText: /log-only|Real sending|unavailable/i }),
      ).toBeVisible()
    })
  })
}
