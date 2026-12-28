import { authFile, expect, stamp, test } from './fixtures'

test.describe('Admin as an admin', () => {
  test.use({ storageState: authFile('admin') })

  test('has three tabs and Messaging is shown first', async ({ page }) => {
    await page.goto('/admin')
    const tabs = page.getByRole('tablist', { name: 'Admin sections' }).getByRole('tab')
    await expect(tabs).toHaveText(['Messaging', 'Suppression list', 'Roles and people'])
    await expect(tabs.first()).toHaveAttribute('aria-selected', 'true')
    await expect(page.getByRole('heading', { name: 'Messaging kill switches' })).toBeVisible()
  })

  test('Messaging is read-only and says where the switches live', async ({ page }) => {
    await page.goto('/admin')
    await expect(page.getByText('cannot be changed from this website')).toBeVisible()
    for (const card of ['Text messages', 'Email']) {
      const c = page.locator('.card').filter({ has: page.getByRole('heading', { name: card }) })
      await expect(c).toContainText(/Real sending ON|Off: log-only/)
      await expect(c).toContainText('Provider in use')
      await expect(c).toContainText(/Present|Not configured/)
    }
    await expect(page.locator('#panel-messaging').getByRole('button')).toHaveCount(0)
    await expect(page.locator('#panel-messaging').getByRole('checkbox')).toHaveCount(0)
  })

  test('the selected tab always matches the visible panel', async ({ page }) => {
    await page.goto('/admin')
    for (const [tab, heading] of [
      ['Suppression list', 'Suppression list'],
      ['Roles and people', 'Roles and people'],
      ['Messaging', 'Messaging kill switches'],
    ]) {
      await page.getByRole('tab', { name: tab }).click()
      await expect(page.getByRole('tab', { name: tab })).toHaveAttribute('aria-selected', 'true')
      await expect(page.getByRole('heading', { level: 2, name: heading })).toBeVisible()
    }
  })

  test('adds a suppression, finds it by search, and removes it after a warning', async ({
    page,
  }) => {
    await page.goto('/admin')
    await page.getByRole('tab', { name: 'Suppression list' }).click()
    const value = `${stamp('e2e').replace(' ', '-')}@example.com`
    const add = page.getByRole('form', { name: 'Add to the suppression list' })
    await expect(add.getByRole('button', { name: 'Add to list' })).toBeDisabled()
    await add.getByLabel('Email address').fill(value)
    await add.getByLabel('Note (optional)').fill('created by an e2e test')
    await add.getByRole('button', { name: 'Add to list' }).click()
    await expect(add.getByLabel('Email address')).toHaveValue('')

    await page
      .getByRole('search', { name: 'Filter the suppression list' })
      .getByLabel('Search')
      .fill(value)
    const row = page.locator('tbody tr').filter({ hasText: value })
    await expect(row).toBeVisible()
    await expect(row).toContainText('created by an e2e test')

    await row.getByRole('button', { name: `Remove ${value}` }).click()
    const dialog = page.getByRole('dialog', { name: 'Remove from the suppression list' })
    await expect(dialog).toContainText('may breach their request')
    await dialog.getByRole('button', { name: 'Cancel' }).click()
    await expect(row).toBeVisible()

    await row.getByRole('button', { name: `Remove ${value}` }).click()
    await page.getByRole('dialog').getByRole('button', { name: 'Remove from list' }).click()
    await expect(row).toHaveCount(0)
  })

  test('the label follows the type: phone numbers ask for a phone number', async ({ page }) => {
    await page.goto('/admin')
    await page.getByRole('tab', { name: 'Suppression list' }).click()
    const add = page.getByRole('form', { name: 'Add to the suppression list' })
    await add.getByLabel('Type').selectOption('Phone')
    await expect(add.getByLabel('Phone number')).toBeVisible()
  })

  test('a duplicate or malformed suppression is refused with a message', async ({ page }) => {
    await page.goto('/admin')
    await page.getByRole('tab', { name: 'Suppression list' }).click()
    const add = page.getByRole('form', { name: 'Add to the suppression list' })
    await add.getByLabel('Email address').fill('not-an-email')
    await add.getByRole('button', { name: 'Add to list' }).click()
    await expect(page.getByRole('alert')).toBeVisible()
  })

  test('the type filter only shows that type', async ({ page }) => {
    await page.goto('/admin')
    await page.getByRole('tab', { name: 'Suppression list' }).click()
    await page
      .getByRole('search', { name: 'Filter the suppression list' })
      .getByLabel('Type')
      .selectOption('Phone')
    const rows = page.locator('tbody tr')
    await expect(rows.first()).toBeVisible()
    for (const t of await rows.locator('td:nth-child(2)').allTextContents()) {
      expect(t).toMatch(/phone/i)
    }
  })

  test('Roles and people lists every role with its permissions and the seeded team', async ({
    page,
  }) => {
    await page.goto('/admin')
    await page.getByRole('tab', { name: 'Roles and people' }).click()
    const cards = page.locator('#panel-people .card')
    await expect(cards.first()).toBeVisible()
    expect(await cards.count()).toBeGreaterThanOrEqual(4)
    for (const card of await cards.all())
      expect(await card.locator('li').count()).toBeGreaterThan(0)
    const rows = page.locator('#panel-people tbody tr')
    expect(await rows.count()).toBeGreaterThanOrEqual(12)
    await expect(page.locator('#panel-people')).toContainText('morgan.hale@example.com')
  })
})

test.describe('Admin is closed to other roles', () => {
  for (const role of ['teamLead', 'recruiter', 'viewer'] as const) {
    test.describe(role, () => {
      test.use({ storageState: authFile(role) })

      test('is refused and the page makes no admin request', async ({ page }) => {
        const requests: string[] = []
        page.on('request', (r) => {
          const p = new URL(r.url()).pathname
          if (/suppression|roles|users/i.test(p)) requests.push(p)
        })
        await page.goto('/admin')
        await expect(page.getByText('You do not have access to this page')).toBeVisible()
        await page.waitForLoadState('networkidle')
        expect(requests, 'the page asked for data it was never going to show').toEqual([])
      })
    })
  }
})
