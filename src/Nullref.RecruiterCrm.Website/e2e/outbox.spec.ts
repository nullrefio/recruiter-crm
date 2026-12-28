import { authFile, expect, test, type Page } from './fixtures'

test.use({ storageState: authFile('teamLead') })

const rows = (page: Page) => page.locator('tbody tr')

test('lists messages with every column and honest labelling', async ({ page }) => {
  await page.goto('/outbox')
  await expect(rows(page).first()).toBeVisible()
  for (const col of ['When', 'Prospect', 'Channel', 'Direction', 'Status', 'Sent by', 'Message']) {
    await expect(page.getByRole('columnheader', { name: col, exact: true })).toBeVisible()
  }
})

test('the page notice, the header banner and Admin all agree on whether sending is live', async ({
  browser,
  page,
}) => {
  await page.goto('/outbox')
  const banner = (await page.locator('.banner').textContent()) ?? ''
  const notice = (await page.locator('.notice').first().textContent()) ?? ''
  const bannerLog = /log-only/i.test(banner)
  expect(/log-only/i.test(notice), 'notice and banner disagree').toBe(bannerLog)

  const ctx = await browser.newContext({ storageState: authFile('admin') })
  const admin = await ctx.newPage()
  await admin.goto('/admin')
  await expect(admin.getByRole('heading', { name: 'Text messages' })).toBeVisible()
  const badges = await admin.locator('#panel-messaging .card .badge').allTextContents()
  expect(
    badges.every((b) => /log-only/i.test(b)),
    'Admin disagrees with the banner',
  ).toBe(bannerLog)
  await ctx.close()
})

test('with the log-only sender, no outbound row claims to be a real send', async ({ page }) => {
  await page.goto('/outbox')
  const banner = (await page.locator('.banner').textContent()) ?? ''
  test.skip(!/log-only/i.test(banner), 'Real sending is switched on in this environment')
  await expect(page.getByText(/\(real provider\)/)).toHaveCount(0)
  await expect(page.getByText('LogOnly (not sent)').first()).toBeVisible()
})

test('the direction filter shows only that direction', async ({ page }) => {
  await page.goto('/outbox')
  await page.getByLabel('Direction').selectOption('Inbound')
  await expect(rows(page).first().or(page.getByText('No messages'))).toBeVisible()
  test.skip((await rows(page).count()) === 0, 'No inbound messages')
  const direction = rows(page).locator('td:nth-child(4)')
  // The table shows the previous results until the filtered ones arrive: wait for them.
  await expect
    .poll(async () => (await direction.allTextContents()).every((t) => /inbound/i.test(t)))
    .toBe(true)
})

test('the channel and status filters combine, and an empty result says so', async ({ page }) => {
  await page.goto('/outbox')
  await page.getByLabel('Channel').selectOption('Email')
  await expect(rows(page).first()).toBeVisible()
  const channel = rows(page).locator('td:nth-child(3)')
  await expect
    .poll(async () => (await channel.allTextContents()).every((t) => /email/i.test(t)))
    .toBe(true)
  await page.getByLabel('Status').selectOption('Blocked')
  await page.getByLabel('Direction').selectOption('Inbound')
  // An inbound message can never be Blocked, so this combination is empty.
  await expect(page.getByText('No messages')).toBeVisible()
  await expect(page.getByText('None match these filters.')).toBeVisible()
})

test('blocked messages say they were refused, not sent', async ({ page }) => {
  await page.goto('/outbox')
  await page.getByLabel('Status').selectOption('Blocked')
  test.skip((await rows(page).count()) === 0, 'No blocked messages in this database')
  await expect(page.getByText('Not sent: refused by the contact gate').first()).toBeVisible()
  await expect(page.getByText('LogOnly (not sent)')).toHaveCount(0)
})

test('Show reveals the message and Hide closes it', async ({ page }) => {
  await page.goto('/outbox')
  const first = rows(page).first()
  const button = first.getByRole('button', { name: 'Show' })
  await button.click()
  await expect(first.getByRole('button', { name: 'Hide' })).toHaveAttribute('aria-expanded', 'true')
  await expect(first.locator('.preview')).toContainText(/From .+ to .+/)
  await first.getByRole('button', { name: 'Hide' }).click()
  await expect(first.locator('.preview')).toHaveCount(0)
})

test('a prospect name opens their profile', async ({ page }) => {
  await page.goto('/outbox')
  const link = rows(page).first().getByRole('link')
  const name = ((await link.textContent()) ?? '').trim()
  await link.click()
  await expect(page.getByRole('heading', { level: 1, name })).toBeVisible()
})

test('paging works and a filter change returns to page 1', async ({ page }) => {
  await page.goto('/outbox')
  const pager = page.getByRole('navigation', { name: 'Pagination' })
  test.skip((await pager.count()) === 0, 'Only one page of messages')
  await pager.getByRole('button', { name: 'Next' }).click()
  await expect(pager).toContainText('Page 2 of')
  await page.getByLabel('Channel').selectOption('Sms')
  await expect(page.getByText(/Page 2 of/)).toHaveCount(0)
})

test.describe('as a viewer', () => {
  test.use({ storageState: authFile('viewer') })

  test('can read the outbox', async ({ page }) => {
    await page.goto('/outbox')
    await expect(page.getByRole('heading', { level: 1, name: 'Outbox' })).toBeVisible()
    // A Viewer sees only their own prospects' messages and cannot own prospects, so the outbox is
    // empty for them by design; what matters is that it loads without an error.
    await expect(rows(page).first().or(page.getByText('No messages'))).toBeVisible()
    await expect(page.getByRole('alert')).toHaveCount(0)
  })
})
