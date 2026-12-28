import { authFile, expect, test } from './fixtures'

test.describe('Today as a recruiter', () => {
  test.use({ storageState: authFile('recruiter') })

  test('shows the three summary tiles with numbers', async ({ page }) => {
    await page.goto('/today')
    const tiles = page.getByLabel('Follow-up summary')
    await expect(tiles).toBeVisible()
    for (const label of ['Overdue', 'Due today', 'Open in all']) {
      await expect(tiles.locator('.tile').filter({ hasText: label })).toBeVisible()
    }
    for (const n of await tiles.locator('.tile strong').allTextContents()) {
      expect(Number(n)).toBeGreaterThanOrEqual(0)
    }
  })

  test('the tiles agree with the lists under them', async ({ page }) => {
    await page.goto('/today')
    const tile = async (label: string) =>
      Number(
        await page
          .getByLabel('Follow-up summary')
          .locator('.tile')
          .filter({ hasText: label })
          .locator('strong')
          .textContent(),
      )
    const overdue = await tile('Overdue')
    const dueToday = await tile('Due today')
    const open = await tile('Open in all')
    expect(open).toBeGreaterThanOrEqual(overdue + dueToday)

    // Each list shows at most 20 rows.
    const rows = (heading: string) =>
      page.getByRole('region', { name: heading }).locator('li').count()
    await expect(page.getByRole('heading', { name: 'Overdue follow-ups' })).toBeVisible()
    expect(await rows('Overdue follow-ups')).toBe(Math.min(overdue, 20))
    expect(await rows('Due today')).toBe(Math.min(dueToday, 20))
  })

  test('each follow-up links to its prospect', async ({ page }) => {
    await page.goto('/today')
    const link = page.getByRole('region', { name: 'Overdue follow-ups' }).locator('li a').first()
    test.skip((await link.count()) === 0, 'No overdue follow-ups for this user')
    const name = (await link.textContent()) ?? ''
    await link.click()
    await expect(page).toHaveURL(/\/prospects\/[0-9a-f-]{36}/)
    await expect(page.getByRole('heading', { level: 1 })).toContainText(name.trim())
  })

  test('a recruiter, who cannot open the outbox, is told where replies are', async ({ page }) => {
    await page.goto('/today')
    await expect(page.getByText('Replies are in the outbox')).toBeVisible()
  })
})

test.describe('Today as a team lead', () => {
  test.use({ storageState: authFile('teamLead') })

  test('lists new replies, each linking to a prospect', async ({ page }) => {
    await page.goto('/today')
    const replies = page.getByRole('region', { name: 'New replies' })
    await expect(replies).toBeVisible()
    await expect(page.getByText('Replies are in the outbox')).toHaveCount(0)
    const items = replies.locator('li')
    test.skip((await items.count()) === 0, 'No inbound messages in this database')
    await expect(items.first().getByRole('link')).toBeVisible()
    expect(await items.count()).toBeLessThanOrEqual(8)
  })
})

test.describe('Today as a viewer', () => {
  test.use({ storageState: authFile('viewer') })

  test('cannot complete follow-ups and is told why', async ({ page }) => {
    await page.goto('/today')
    const buttons = page.getByRole('button', { name: /^Mark done/ })
    test.skip((await buttons.count()) === 0, 'No follow-ups visible to this user')
    for (let i = 0; i < (await buttons.count()); i++) {
      await expect(buttons.nth(i)).toBeDisabled()
      await expect(buttons.nth(i)).toHaveAttribute('title', /cannot complete/i)
    }
  })
})
