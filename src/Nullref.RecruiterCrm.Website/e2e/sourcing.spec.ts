import { authFile, expect, test } from './fixtures'

test.describe('Sourcing as a recruiter', () => {
  test.use({ storageState: authFile('recruiter') })

  test('starts empty and will not search without a criterion', async ({ page }) => {
    await page.goto('/sourcing')
    await expect(page.getByText('Search the registry')).toBeVisible()
    const form = page.getByRole('form', { name: 'Registry search' })
    await expect(form.getByRole('button', { name: 'Search' })).toBeDisabled()
    await expect(form.getByText('Enter at least one criterion to search.')).toBeVisible()
    await expect(page.getByRole('form', { name: 'Save this search' })).toHaveCount(0)
  })

  test('typing a criterion enables Search and offers Save, Reset clears both', async ({ page }) => {
    await page.goto('/sourcing')
    const form = page.getByRole('form', { name: 'Registry search' })
    await form.getByLabel('Specialty').fill('family medicine')
    await expect(form.getByRole('button', { name: 'Search' })).toBeEnabled()
    await expect(page.getByRole('form', { name: 'Save this search' })).toBeVisible()
    await form.getByRole('button', { name: 'Reset' }).click()
    await expect(form.getByLabel('Specialty')).toHaveValue('')
    await expect(form.getByRole('button', { name: 'Search' })).toBeDisabled()
    await expect(page.getByRole('form', { name: 'Save this search' })).toHaveCount(0)
  })

  test('the radius is limited to 100 miles', async ({ page }) => {
    await page.goto('/sourcing')
    const radius = page.getByLabel('Radius (miles)')
    await expect(radius).toHaveAttribute('max', '100')
    await expect(radius).toHaveAttribute('min', '1')
  })

  test('searching shows registry results or the API own error, never made-up rows', async ({
    page,
  }) => {
    await page.goto('/sourcing')
    const form = page.getByRole('form', { name: 'Registry search' })
    await form.getByLabel('Specialty').fill('family medicine')
    await form.getByLabel('States').fill('GA')
    await form.getByRole('button', { name: 'Search' }).click()
    const failed = page.getByRole('alert').filter({ hasText: 'The search failed' })
    const rows = page.getByRole('checkbox', { name: /^Select / })
    const none = page.getByText('No providers match')
    await expect(failed.or(rows.first()).or(none)).toBeVisible({ timeout: 30_000 })
    test.skip(await failed.isVisible(), 'NpiData is not configured for this API')
    test.skip(await none.isVisible(), 'Registry returned nothing for this search')
    await expect(page.getByRole('button', { name: 'Add 0 selected as prospects' })).toBeDisabled()
    await rows.first().check()
    await expect(page.getByRole('button', { name: 'Add 1 selected as prospects' })).toBeEnabled()
    await expect(page.getByText('Nothing is sent to them.')).toBeVisible()
  })

  test('saves a search, lists it, and deletes it after a warning', async ({ page }) => {
    await page.goto('/sourcing')
    const name = `e2e search ${Date.now().toString(36)}`
    const form = page.getByRole('form', { name: 'Registry search' })
    await form.getByLabel('Last name').fill('Smith')
    await page
      .getByRole('form', { name: 'Save this search' })
      .getByLabel('Save this search as')
      .fill(name)
    await page.getByRole('button', { name: 'Save search' }).click()
    const saved = page.getByRole('region', { name: 'Saved searches' })
    await expect(saved.getByText(name)).toBeVisible()
    await expect(saved.locator('li').filter({ hasText: name })).toContainText('Never run')

    await page.getByRole('button', { name: `Delete ${name}` }).click()
    const dialog = page.getByRole('dialog', { name: 'Delete saved search' })
    await expect(dialog).toContainText('Prospects already added from it are not affected')
    await dialog.getByRole('button', { name: 'Cancel' }).click()
    await expect(saved.getByText(name)).toBeVisible()

    await page.getByRole('button', { name: `Delete ${name}` }).click()
    await page.getByRole('dialog').getByRole('button', { name: 'Delete saved search' }).click()
    await expect(saved.getByText(name)).toHaveCount(0)
  })

  test('running a saved search fills the form from it', async ({ page }) => {
    await page.goto('/sourcing')
    const run = page.getByRole('button', { name: /^Run / }).first()
    test.skip((await run.count()) === 0, 'No saved search in this database')
    await run.click()
    const form = page.getByRole('form', { name: 'Registry search' })
    await expect
      .poll(async () => {
        const values = await form
          .locator('input')
          .evaluateAll(
            (els) => (els as HTMLInputElement[]).filter((e) => e.type === 'text' && e.value).length,
          )
        return values
      })
      .toBeGreaterThan(0)
    const failed = page.getByRole('alert')
    const table = page.getByRole('table', { name: 'Registry results' })
    await expect(failed.or(table).or(page.getByText('No providers match'))).toBeVisible({
      timeout: 30_000,
    })
  })
})

test.describe('Sourcing is closed to roles without SourceProspects', () => {
  test.use({ storageState: authFile('viewer') })

  test('a viewer typing the address gets the refusal and no search form', async ({ page }) => {
    await page.goto('/sourcing')
    await expect(page.getByText('You do not have access to this page')).toBeVisible()
    await expect(page.getByRole('form', { name: 'Registry search' })).toHaveCount(0)
  })
})
