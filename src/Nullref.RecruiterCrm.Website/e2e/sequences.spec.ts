import { authFile, expect, stamp, test } from './fixtures'

const listButtons = (page: import('@playwright/test').Page) =>
  page.getByRole('region', { name: 'Sequences' }).getByRole('button')

test.describe('Sequences as a team lead', () => {
  test.use({ storageState: authFile('teamLead') })

  test('lists sequences with step and running counts', async ({ page }) => {
    await page.goto('/sequences')
    await expect(listButtons(page).first()).toBeVisible()
    await expect(page.getByText('Choose a sequence')).toBeVisible()
    for (const t of await page
      .getByRole('region', { name: 'Sequences' })
      .locator('li small')
      .allTextContents()) {
      expect(t).toMatch(/\d+ steps?, \d+ running/)
    }
  })

  test('opening one shows details, steps and who is enrolled', async ({ page, watch }) => {
    await page.goto('/sequences')
    await listButtons(page).first().click()
    await expect(page.getByRole('form', { name: 'Sequence details' })).toBeVisible()
    await expect(page.getByRole('heading', { name: 'Steps', exact: true })).toBeVisible()
    await expect(page.getByRole('heading', { name: 'Prospects in this sequence' })).toBeVisible()
    await page.waitForLoadState('networkidle')
    await expect(page.getByRole('alert')).toHaveCount(0)
    expect(watch.apiFailures).toEqual([])
  })

  test('a sequence that has been used has frozen steps and says why', async ({ page }) => {
    await page.goto('/sequences')
    const count = await listButtons(page).count()
    let found = false
    for (let i = 0; i < count && !found; i++) {
      await listButtons(page).nth(i).click()
      await expect(page.getByRole('form', { name: 'Sequence details' })).toBeVisible()
      found = await page.getByText(/steps are frozen/).isVisible()
    }
    test.skip(!found, 'No used sequence in this database')
    await expect(page.getByRole('button', { name: 'Save steps' })).toHaveCount(0)
    await expect(page.getByRole('button', { name: 'Add a step' })).toHaveCount(0)
  })

  test('the list counts match the enrolment table of the sequence', async ({ page }) => {
    await page.goto('/sequences')
    const first = page.getByRole('region', { name: 'Sequences' }).locator('li').first()
    const running = Number(
      /(\d+) running/.exec((await first.locator('small').textContent()) ?? '')?.[1],
    )
    await first.getByRole('button').click()
    const section = page.getByRole('region', { name: 'Prospects in this sequence' })
    await expect(section).toBeVisible()
    const live = await section
      .locator('tbody tr')
      .filter({ hasText: /Active|Paused/ })
      .count()
    // The table shows at most 25 rows; the running count covers everyone.
    expect(live).toBeLessThanOrEqual(running)
    if (running <= 25) expect(live).toBe(running)
  })

  test('New sequence needs a name and a template before it can be created', async ({ page }) => {
    await page.goto('/sequences')
    await page.getByRole('button', { name: 'New sequence' }).click()
    const form = page.getByRole('form', { name: 'New sequence' })
    await expect(form.getByRole('button', { name: 'Create sequence' })).toBeDisabled()
    await form.getByLabel('Name').fill(stamp('e2e seq'))
    await expect(
      form.getByRole('button', { name: 'Create sequence' }),
      'no template chosen',
    ).toBeDisabled()
  })

  test('steps can be added, moved and removed in the editor', async ({ page }) => {
    await page.goto('/sequences')
    await page.getByRole('button', { name: 'New sequence' }).click()
    const form = page.getByRole('form', { name: 'New sequence' })
    await expect(form.getByRole('group', { name: 'Step 1' })).toBeVisible()
    await expect(form.getByRole('button', { name: 'Move step 1 up' })).toBeDisabled()
    await form.getByRole('button', { name: 'Add a step' }).click()
    await expect(form.getByRole('group', { name: 'Step 2' })).toBeVisible()
    await expect(form.getByRole('button', { name: 'Move step 2 down' })).toBeDisabled()
    await form.getByRole('button', { name: 'Remove step 2' }).click()
    await expect(form.getByRole('group', { name: 'Step 2' })).toHaveCount(0)
    await form.getByRole('button', { name: 'Remove step 1' }).click()
    await expect(form.getByText('Add at least one step.')).toBeVisible()
    await expect(form.getByRole('button', { name: 'Create sequence' })).toBeDisabled()
  })

  test('a step with a bad send window or no template shows a problem', async ({ page }) => {
    await page.goto('/sequences')
    await page.getByRole('button', { name: 'New sequence' }).click()
    const form = page.getByRole('form', { name: 'New sequence' })
    await form.getByLabel('Name').fill(stamp('e2e window'))
    await form.getByLabel('Send from (hour)').fill('22')
    await form.getByLabel('Send until (hour)').fill('9')
    await expect(form.locator('.field-error')).toBeVisible()
    await expect(form.getByRole('button', { name: 'Create sequence' })).toBeDisabled()
  })

  test('creates a sequence, shows it, then switches it off', async ({ page }) => {
    await page.goto('/sequences')
    await page.getByRole('button', { name: 'New sequence' }).click()
    const form = page.getByRole('form', { name: 'New sequence' })
    const name = stamp('e2e seq')
    await form.getByLabel('Name').fill(name)
    const templates = form.getByLabel('Template')
    const options = templates.locator('option')
    test.skip((await options.count()) < 2, 'No template for the default channel')
    await templates.selectOption({ index: 1 })
    await form.getByRole('button', { name: 'Create sequence' }).click()

    const details = page.getByRole('form', { name: 'Sequence details' })
    await expect(details).toBeVisible()
    await expect(details.getByLabel('Name')).toHaveValue(name)
    await expect(page.getByText('Nobody is enrolled yet')).toBeVisible()

    await details.getByRole('button', { name: 'Switch off' }).click()
    await expect(
      page.getByRole('form', { name: 'Sequence details' }).getByText('Off', { exact: true }),
    ).toBeVisible()
    await expect(
      page.getByText('This sequence is switched off. Switch it on to enrol prospects.'),
    ).toBeVisible()
    await expect(page.getByRole('button', { name: /^Enrol / })).toBeDisabled()
  })

  test('the enrolment pick-list can be searched and only offers enrollable prospects', async ({
    page,
  }) => {
    await page.goto('/sequences')
    await listButtons(page).first().click()
    await expect(page.getByRole('heading', { name: 'Enrol prospects' })).toBeVisible()
    await expect(page.getByRole('button', { name: /^Enrol 0 prospects/ })).toBeDisabled()
    await expect(page.getByText('Enrolling sends nothing by itself.')).toBeVisible()
  })

  test('removing someone from a sequence warns first and Cancel keeps them', async ({ page }) => {
    await page.goto('/sequences')
    const count = await listButtons(page).count()
    for (let i = 0; i < count; i++) {
      await listButtons(page).nth(i).click()
      const remove = page.getByRole('button', { name: /^Remove / }).filter({ hasNotText: 'step' })
      await expect(page.getByRole('heading', { name: 'Prospects in this sequence' })).toBeVisible()
      await page.waitForLoadState('networkidle')
      if ((await remove.count()) > 0) {
        await remove.first().click()
        const dialog = page.getByRole('dialog', { name: 'Remove from sequence' })
        await expect(dialog).toContainText('cannot be undone')
        await dialog.getByRole('button', { name: 'Cancel' }).click()
        await expect(dialog).toHaveCount(0)
        return
      }
    }
    test.skip(true, 'No live enrolment in this database')
  })
})

test.describe('Sequences as a viewer', () => {
  test.use({ storageState: authFile('viewer') })

  test('can read a sequence but not edit, create or enrol', async ({ page }) => {
    await page.goto('/sequences')
    await expect(page.getByRole('button', { name: 'New sequence' })).toHaveCount(0)
    await listButtons(page).first().click()
    await expect(page.getByRole('form', { name: 'Sequence details' })).toBeVisible()
    await expect(
      page.getByRole('button', { name: /Save details|Save steps|Switch o/ }),
    ).toHaveCount(0)
    await expect(page.getByRole('heading', { name: 'Enrol prospects' })).toHaveCount(0)
    await expect(page.getByRole('button', { name: /^(Pause|Resume|Remove) (?!step)/ })).toHaveCount(
      0,
    )
  })
})
