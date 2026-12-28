import { authFile, expect, test, type Page } from './fixtures'

const rows = (page: Page) => page.locator('tbody tr')

test.describe('Prospects as an admin', () => {
  test.use({ storageState: authFile('admin') })

  test('lists prospects in a table with every column', async ({ page }) => {
    await page.goto('/prospects')
    await expect(page.getByText('You can see every prospect.')).toBeVisible()
    for (const col of ['Name', 'Stage', 'Specialty', 'Location', 'Owner', 'Stage changed']) {
      await expect(page.getByRole('columnheader', { name: col, exact: true })).toBeVisible()
    }
    await expect(rows(page).first()).toBeVisible()
    expect(await rows(page).count()).toBeLessThanOrEqual(25)
  })

  test('pages forward and back, and the address keeps the page', async ({ page }) => {
    await page.goto('/prospects')
    const pager = page.getByRole('navigation', { name: 'Pagination' })
    await expect(pager).toBeVisible()
    await expect(pager.getByRole('button', { name: 'Previous' })).toBeDisabled()
    const firstOnPage1 = await rows(page).first().textContent()
    await pager.getByRole('button', { name: 'Next' }).click()
    await expect(page).toHaveURL(/page=2/)
    await expect(pager).toContainText('Page 2 of')
    expect(await rows(page).first().textContent()).not.toBe(firstOnPage1)
    await page.reload()
    await expect(pager).toContainText('Page 2 of')
    await pager.getByRole('button', { name: 'Previous' }).click()
    await expect(pager).toContainText('Page 1 of')
  })

  test('the stage filter narrows the list, goes in the address, and clears', async ({ page }) => {
    await page.goto('/prospects')
    await page.getByLabel('Stage', { exact: true }).selectOption('DoNotContact')
    await expect(page).toHaveURL(/stage=DoNotContact/)
    await expect(rows(page).first()).toBeVisible()
    const stages = await rows(page).locator('td:nth-child(3)').allTextContents()
    expect(stages.length).toBeGreaterThan(0)
    for (const s of stages) expect(s).toMatch(/do not contact/i)
    await page.getByRole('button', { name: 'Clear filters' }).click()
    await expect(page).not.toHaveURL(/stage=/)
    await expect(page.getByLabel('Stage', { exact: true })).toHaveValue('')
  })

  test('searching by name finds that person, and a nonsense search finds no one', async ({
    page,
  }) => {
    await page.goto('/prospects')
    const link = rows(page).first().getByRole('link').first()
    const name = ((await link.textContent()) ?? '').trim()
    const last = name.split(' ').slice(-1)[0]
    await page.getByLabel('Search by name').fill(last)
    await page.getByRole('button', { name: 'Search' }).click()
    await expect(page).toHaveURL(/q=/)
    const names = rows(page).getByRole('link')
    await expect(names.first()).toContainText(last, { ignoreCase: true })
    await expect
      .poll(async () =>
        (await names.allTextContents()).every((t) => t.toLowerCase().includes(last.toLowerCase())),
      )
      .toBe(true)
    await page.getByLabel('Search by name').fill('zzzzqqqq-nobody')
    await page.getByRole('button', { name: 'Search' }).click()
    await expect(page.getByText('No prospects match')).toBeVisible()
    await expect(page.getByText('Try clearing a filter.')).toBeVisible()
  })

  test('the owner filter lists people and filters by them', async ({ page }) => {
    await page.goto('/prospects')
    const owner = page.getByLabel('Owner', { exact: true })
    // The people arrive from the API after the page renders.
    await expect.poll(() => owner.locator('option').count()).toBeGreaterThan(2)
    await owner.selectOption({ index: 1 })
    await expect(page).toHaveURL(/owner=/)
    const chosen = (await owner.locator('option:checked').textContent())?.trim() ?? ''
    await expect(rows(page).first()).toBeVisible()
    // Wait for the filtered results: the table shows the previous ones until they arrive.
    const column = (await page.locator('thead th').allTextContents()).indexOf('Owner') + 1
    expect(column, 'the Owner column').toBeGreaterThan(0)
    await expect
      .poll(async () =>
        (await rows(page).locator(`td:nth-child(${column})`).allTextContents()).every(
          (o) => o.trim() === chosen,
        ),
      )
      .toBe(true)
  })

  test('a name opens that prospect, and Back to prospects returns', async ({ page }) => {
    await page.goto('/prospects')
    const link = rows(page).first().getByRole('link').first()
    const name = ((await link.textContent()) ?? '').trim()
    await link.click()
    await expect(page.getByRole('heading', { level: 1, name })).toBeVisible()
    await page.getByRole('link', { name: 'Back to prospects' }).click()
    await expect(page.getByRole('heading', { level: 1, name: 'Prospects' })).toBeVisible()
  })

  test('odd addresses do not break the list', async ({ page }) => {
    for (const q of ['?stage=NotAStage', '?page=0', '?page=-3', '?page=abc', '?page=99999']) {
      await page.goto(`/prospects${q}`)
      await expect(page.getByRole('heading', { level: 1, name: 'Prospects' }), q).toBeVisible()
      await page.waitForLoadState('networkidle')
      await expect(page.getByRole('alert'), `${q} shows an error`).toHaveCount(0)
    }
  })

  test('a page past the end offers a way back to results', async ({ page }) => {
    await page.goto('/prospects?page=99999')
    await page.waitForLoadState('networkidle')
    const back = page
      .getByRole('navigation', { name: 'Pagination' })
      .or(page.getByRole('button', { name: 'Clear filters' }))
      .or(page.getByRole('button', { name: 'Back to the first page' }))
      .or(rows(page).first())
    await expect(back, 'an empty page with no pager or way back').toBeVisible()
  })
})

test.describe('Prospects as a recruiter', () => {
  test.use({ storageState: authFile('recruiter') })

  test('only their own prospects, and the page says so', async ({ page }) => {
    await page.goto('/prospects')
    await expect(page.getByText('You can see the prospects you own.')).toBeVisible()
    const owners = new Set(
      (await rows(page).locator('td:nth-child(6)').allTextContents()).map((t) => t.trim()),
    )
    expect([...owners]).toEqual(['Priya Raman'])
  })

  test('selecting a prospect opens the enrol bar, which needs a sequence', async ({ page }) => {
    await page.goto('/prospects')
    await expect(page.getByLabel('Enrol in a sequence')).toHaveCount(0)
    await rows(page).first().getByRole('checkbox').check()
    const bar = page.getByLabel('Enrol in a sequence')
    await expect(bar).toBeVisible()
    await expect(bar.getByRole('button', { name: /^Enrol 1 prospect/ })).toBeDisabled()
    await rows(page).nth(1).getByRole('checkbox').check()
    await expect(bar.getByRole('button', { name: /^Enrol 2 prospects/ })).toBeDisabled()
    await rows(page).first().getByRole('checkbox').uncheck()
    await rows(page).nth(1).getByRole('checkbox').uncheck()
    await expect(bar).toHaveCount(0)
  })

  test('changing a filter clears the selection', async ({ page }) => {
    await page.goto('/prospects')
    await rows(page).first().getByRole('checkbox').check()
    await page.getByLabel('Stage', { exact: true }).selectOption('New')
    await expect(page.getByLabel('Enrol in a sequence')).toHaveCount(0)
  })
})

test.describe('Prospects as a team lead and a viewer', () => {
  test('a team lead sees the team scope', async ({ browser }) => {
    const ctx = await browser.newContext({ storageState: authFile('teamLead') })
    const page = await ctx.newPage()
    await page.goto('/prospects')
    await expect(page.getByText("You can see your own prospects and your team's.")).toBeVisible()
    await ctx.close()
  })

  test('a viewer has no checkboxes and no enrol bar', async ({ browser }) => {
    const ctx = await browser.newContext({ storageState: authFile('viewer') })
    const page = await ctx.newPage()
    await page.goto('/prospects')
    await expect(page.getByRole('heading', { level: 1, name: 'Prospects' })).toBeVisible()
    await page.waitForLoadState('networkidle')
    await expect(page.getByRole('columnheader', { name: 'Select' })).toHaveCount(0)
    await expect(page.getByRole('checkbox')).toHaveCount(0)
    await ctx.close()
  })
})
