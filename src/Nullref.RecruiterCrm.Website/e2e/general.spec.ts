import { authFile, expect, pages, test, visiblePages } from './fixtures'

test.describe('structure and gaps that show on every page', () => {
  test.use({ storageState: authFile('admin') })

  test('every page has exactly one level-1 heading', async ({ page }) => {
    const problems: string[] = []
    for (const p of [...visiblePages.admin.map((v) => v.path), '/how-it-works', '/no-such-page']) {
      await page.goto(p)
      await page.waitForLoadState('networkidle')
      const count = await page.getByRole('heading', { level: 1 }).count()
      if (count !== 1) problems.push(`${p} has ${count} level-1 headings`)
    }
    expect(problems).toEqual([])
  })

  test('an unknown address shows Page not found with a way back', async ({ page }) => {
    await page.goto('/this/does/not/exist')
    await expect(page.getByText('Page not found')).toBeVisible()
    await page.getByRole('link', { name: 'Go to Today' }).click()
    await expect(page).toHaveURL(/\/today/)
  })

  test('the skip link jumps to the main content', async ({ page }) => {
    await page.goto('/today')
    await expect(page.getByRole('navigation', { name: 'Main' })).toBeVisible()
    await page.keyboard.press('Tab')
    const skip = page.getByRole('link', { name: 'Skip to content' })
    await expect(skip).toBeFocused()
    await page.keyboard.press('Enter')
    await expect(page.locator('#main')).toBeFocused()
  })

  test('multi-line text boxes are a fixed size', async ({ page }) => {
    await page.goto(pages.templates.path)
    await page.getByRole('button', { name: 'New template' }).click()
    const box = page.getByLabel('Message', { exact: true })
    await expect(box).toBeVisible()
    expect(await box.evaluate((e) => getComputedStyle(e).resize)).toBe('none')
  })

  test('the footer is present', async ({ page }) => {
    await page.goto('/today')
    await expect(page.locator('footer')).toBeVisible()
  })
})

test.describe('a phone-width screen', () => {
  test.use({ storageState: authFile('admin'), viewport: { width: 375, height: 800 } })

  for (const p of [...visiblePages.admin, { path: '/how-it-works', label: 'How it works' }]) {
    test(`${p.label} does not scroll sideways`, async ({ page }) => {
      await page.goto(p.path)
      await page.waitForLoadState('networkidle')
      const overflow = await page.evaluate(
        () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
      )
      expect(overflow, `page is ${overflow}px wider than the screen`).toBeLessThanOrEqual(1)
    })
  }
})
