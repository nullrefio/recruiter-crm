import { expect, test } from '@playwright/test'
import { accounts, signIn } from './fixtures'

// Source -> enrol -> outbox -> hand off, as a recruiter, against the live API.
// Needs the API running with seed data. Sourcing also needs NpiData configured; if it is not,
// the search shows the API's own error and this test skips rather than faking results.
test.describe.serial('recruiter workflow', () => {
  test('source prospects from the registry', async ({ page }) => {
    await signIn(page, accounts.recruiter)
    await page
      .getByRole('navigation', { name: 'Main' })
      .getByRole('link', { name: 'Sourcing' })
      .click()
    await page.getByLabel('Specialty').fill('family medicine')
    await page.getByLabel('States').fill('GA')
    await page.getByRole('button', { name: 'Search', exact: true }).click()

    const failed = page.getByRole('alert')
    const firstRow = page.getByRole('checkbox', { name: /^Select / }).first()
    await expect(failed.or(firstRow)).toBeVisible()
    test.skip(await failed.isVisible(), 'NpiData is not configured for this API')

    await firstRow.check()
    await page.getByRole('button', { name: /^Add 1 selected/ }).click()
    await expect(page.getByLabel('Add results')).toBeVisible()
  })

  test('enrol a prospect and see the message in the outbox as log-only', async ({ page }) => {
    await signIn(page, accounts.recruiter)
    await page
      .getByRole('navigation', { name: 'Main' })
      .getByRole('link', { name: 'Prospects' })
      .click()
    await page
      .getByRole('checkbox', { name: /^Select / })
      .first()
      .check()
    const bar = page.getByLabel('Enrol in a sequence')
    const options = bar.getByRole('combobox').locator('option')
    test.skip((await options.count()) < 2, 'No active sequence in this database')
    await bar.getByRole('combobox').selectOption({ index: 1 })
    await bar.getByRole('button', { name: /^Enrol / }).click()
    await expect(page.getByLabel('Enrolment results')).toBeVisible()

    // Recruiters do not hold ViewOutbox, so the Outbox is checked as the team lead who can see it.
    await page.getByRole('button', { name: 'Sign out' }).click()
    await signIn(page, accounts.teamLead)
    await page
      .getByRole('navigation', { name: 'Main' })
      .getByRole('link', { name: 'Outbox' })
      .click()
    await expect(page.getByRole('heading', { level: 1, name: 'Outbox' })).toBeVisible()
    // With the default sender nothing leaves the system; the badge says so.
    await expect(page.getByText('LogOnly (not sent)').first()).toBeVisible()
  })

  test('hand a prospect off to HireHub', async ({ page }) => {
    await signIn(page, accounts.recruiter)
    await page
      .getByRole('navigation', { name: 'Main' })
      .getByRole('link', { name: 'Prospects' })
      .click()
    await page
      .getByRole('main')
      .getByRole('row')
      .getByRole('link', { name: /\w+ \w+/ })
      .first()
      .click()
    const handOff = page.getByRole('button', { name: 'Hand off to HireHub' })
    test.skip(
      (await handOff.count()) === 0 || (await handOff.isDisabled()),
      'First prospect cannot be handed off',
    )
    await handOff.click()
    const dialog = page.getByRole('dialog', { name: 'Hand off to HireHub' })
    await dialog.getByRole('button', { name: 'Hand off to HireHub' }).click()
    await expect(page.getByText(/Handed off|Pending|Synced|Failed/).first()).toBeVisible()
  })
})
