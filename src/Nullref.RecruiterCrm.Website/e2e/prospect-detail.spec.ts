import { authFile, expect, stamp, test, type Page } from './fixtures'

async function openFirstProspect(page: Page) {
  await page.goto('/prospects')
  await page.locator('tbody tr').first().getByRole('link').first().click()
  await expect(page.getByRole('heading', { name: 'Timeline' })).toBeVisible()
}

const panels = [
  'Can we contact them?',
  'Contact points',
  'Consent',
  'Stage and owner',
  'Hand-off to HireHub',
  'Follow-ups',
  'Timeline',
]

test.describe('Prospect profile as a recruiter', () => {
  test.use({ storageState: authFile('recruiter') })

  test('shows every panel without an error', async ({ page, watch }) => {
    await openFirstProspect(page)
    for (const h of [...panels, 'Sequences']) {
      await expect(page.getByRole('heading', { level: 2, name: h, exact: true }), h).toBeVisible()
    }
    await page.waitForLoadState('networkidle')
    await expect(page.getByRole('alert')).toHaveCount(0)
    // GET .../handoff answers 404 for a prospect that has never been handed off; the client treats
    // that as the answer (lib/queries.ts), so it is not a failure.
    expect(
      watch.apiFailures.filter((f) => !/^404 GET \/api\/v1\/prospect\/[^/]+\/handoff$/.test(f)),
    ).toEqual([])
  })

  test('the contact gate gives an answer and a reason for both channels', async ({ page }) => {
    await openFirstProspect(page)
    const gate = page.getByRole('region', { name: 'Can we contact them?' })
    for (const channel of ['Text message', 'Email']) {
      const card = gate
        .locator('.card')
        .filter({ has: page.getByRole('heading', { name: channel }) })
      await expect(card, channel).toBeVisible()
      await expect(card.locator('.badge')).toHaveText(/Can contact|Cannot contact/)
    }
    await expect(gate.locator('p').last()).not.toBeEmpty()
  })

  test('an unknown prospect says so, a malformed id says the same', async ({ page }) => {
    await page.goto('/prospects/00000000-0000-0000-0000-000000000000')
    await expect(page.getByText('Prospect not found')).toBeVisible()
    await page.goto('/prospects/not-an-id')
    await expect(
      page.getByText('Prospect not found'),
      'a malformed id is a bad error',
    ).toBeVisible()
  })

  test('adds a contact point, shows it, then deactivates it', async ({ page }) => {
    await openFirstProspect(page)
    const email = `${stamp('e2e').replace(' ', '-')}@example.com`
    const form = page.getByRole('form', { name: 'Add a contact point' })
    await form.getByLabel('Type').selectOption('Email')
    await form.getByLabel('Email address').fill(email)
    await form.getByRole('button', { name: 'Add' }).click()
    const item = page.getByRole('region', { name: 'Contact points' }).locator('li').filter({
      hasText: email,
    })
    await expect(item).toBeVisible()
    await item.getByRole('button', { name: /^Deactivate/ }).click()
    await expect(item.getByText('Inactive')).toBeVisible()
  })

  test('refuses a badly formed contact point with a message', async ({ page }) => {
    await openFirstProspect(page)
    const form = page.getByRole('form', { name: 'Add a contact point' })
    await form.getByLabel('Type').selectOption('Email')
    await form.getByLabel('Email address').fill('not-an-email')
    await form.getByRole('button', { name: 'Add' }).click()
    await expect(
      page.getByRole('region', { name: 'Contact points' }).getByRole('alert'),
    ).toBeVisible()
  })

  test('logs a note and sees it on the timeline', async ({ page }) => {
    await openFirstProspect(page)
    const subject = stamp('e2e note')
    const form = page.getByRole('form', { name: 'Log an activity' })
    await expect(form.getByRole('button', { name: 'Add to timeline' })).toBeDisabled()
    await form.getByLabel('Subject').fill(subject)
    await form.getByLabel('Details').fill('Written by an end-to-end test.')
    await form.getByRole('button', { name: 'Add to timeline' }).click()
    await expect(page.locator('.timeline').getByText(subject)).toBeVisible()
    await expect(form.getByLabel('Subject')).toHaveValue('')
  })

  test('adds a follow-up and marks it done', async ({ page }) => {
    await openFirstProspect(page)
    const title = stamp('e2e follow-up')
    const form = page.getByRole('form', { name: 'Add a follow-up' })
    await form.getByLabel('Follow-up', { exact: true }).fill(title)
    await form.getByRole('button', { name: 'Add follow-up' }).click()
    const done = page.getByRole('button', { name: `Mark done: ${title}` })
    await expect(done).toBeVisible()
    await done.click()
    await expect(done).toHaveCount(0)
  })

  test('only offers channel-matching contact points when recording consent', async ({ page }) => {
    await openFirstProspect(page)
    const form = page.getByRole('form', { name: 'Record consent' })
    await form.getByLabel('Channel').selectOption('Sms')
    const phones = await form.getByLabel('Contact point').locator('option').allTextContents()
    expect(
      phones.filter((t) => t.includes('@')),
      'an email offered for text consent',
    ).toEqual([])
    await form.getByLabel('Channel').selectOption('Email')
    const emails = await form.getByLabel('Contact point').locator('option').allTextContents()
    expect(
      emails.filter((t) => t !== 'Choose' && !t.includes('@')),
      'a phone offered for email consent',
    ).toEqual([])
    await expect(form.getByRole('button', { name: 'Record consent' })).toBeDisabled()
  })

  test('marking do-not-contact asks first and Cancel changes nothing', async ({ page }) => {
    await openFirstProspect(page)
    const stage = page
      .getByRole('region', { name: 'Stage and owner' })
      .getByLabel('Stage', { exact: true })
    test.skip(await stage.isDisabled(), 'This prospect is locked in its stage')
    const before = await stage.inputValue()
    await stage.selectOption('DoNotContact')
    const dialog = page.getByRole('dialog', { name: 'Mark as do not contact' })
    await expect(dialog).toBeVisible()
    await expect(dialog).toContainText('suppression list')
    await expect(dialog.getByRole('button', { name: 'Cancel' })).toBeFocused()
    await page.keyboard.press('Escape')
    await expect(dialog).toHaveCount(0)
    await expect(stage).toHaveValue(before)
  })

  test('the stage select moves a prospect between ordinary stages', async ({ page }) => {
    await openFirstProspect(page)
    const stage = page
      .getByRole('region', { name: 'Stage and owner' })
      .getByLabel('Stage', { exact: true })
    test.skip(await stage.isDisabled(), 'This prospect is locked in its stage')
    const before = await stage.inputValue()
    const other = before === 'Contacted' ? 'Engaged' : 'Contacted'
    await stage.selectOption(other)
    await expect(stage).toHaveValue(other)
    await page.reload()
    await expect(
      page.getByRole('region', { name: 'Stage and owner' }).getByLabel('Stage', { exact: true }),
    ).toHaveValue(other)
    await page
      .getByRole('region', { name: 'Stage and owner' })
      .getByLabel('Stage', { exact: true })
      .selectOption(before)
    await expect(
      page.getByRole('region', { name: 'Stage and owner' }).getByLabel('Stage', { exact: true }),
    ).toHaveValue(before)
  })

  test('the hand-off dialog spells out the consequences and can be cancelled', async ({ page }) => {
    await openFirstProspect(page)
    const button = page.getByRole('button', { name: 'Hand off to HireHub' })
    test.skip((await button.count()) === 0 || (await button.isDisabled()), 'Cannot hand off')
    await button.click()
    const dialog = page.getByRole('dialog', { name: 'Hand off to HireHub' })
    await expect(dialog).toContainText('does not message the prospect')
    await dialog.getByRole('button', { name: 'Cancel' }).click()
    await expect(dialog).toHaveCount(0)
  })

  test('a recruiter has no owner picker (only leads and admins reassign)', async ({ page }) => {
    await openFirstProspect(page)
    await expect(
      page.getByRole('region', { name: 'Stage and owner' }).getByLabel('Owner'),
    ).toHaveCount(0)
  })
})

test.describe('Prospect profile as an admin', () => {
  test.use({ storageState: authFile('admin') })

  test('can see the owner picker, listing only active non-viewers', async ({ page }) => {
    await openFirstProspect(page)
    const owner = page.getByRole('region', { name: 'Stage and owner' }).getByLabel('Owner')
    await expect(owner).toBeVisible()
    const names = await owner.locator('option').allTextContents()
    expect(names.length).toBeGreaterThan(1)
    expect(names).not.toContain('Riley Chen')
  })

  test('an admin can open a do-not-contact prospect and see its stage', async ({ page }) => {
    await page.goto('/prospects?stage=DoNotContact')
    await page.locator('tbody tr').first().getByRole('link').first().click()
    const stage = page
      .getByRole('region', { name: 'Stage and owner' })
      .getByLabel('Stage', { exact: true })
    await expect(stage).toBeVisible()
    await expect(stage).toHaveValue('DoNotContact')
  })
})

test.describe('Prospect profile as a viewer', () => {
  test.use({ storageState: authFile('viewer') })

  test('reads everything but has no way to change anything', async ({ page }) => {
    await page.goto('/prospects')
    const first = page.locator('tbody tr').first()
    await expect(first.or(page.getByText('No prospects match'))).toBeVisible()
    test.skip(
      !(await first.isVisible()),
      'A Viewer sees only prospects they own and cannot own any, so there is no profile to open',
    )
    await openFirstProspect(page)
    for (const form of [
      'Add a contact point',
      'Record consent',
      'Add a follow-up',
      'Log an activity',
    ]) {
      await expect(page.getByRole('form', { name: form }), form).toHaveCount(0)
    }
    await expect(
      page.getByRole('region', { name: 'Stage and owner' }).getByLabel('Stage', { exact: true }),
    ).toBeDisabled()
    await expect(
      page.getByRole('button', { name: /^(Withdraw|Deactivate|Reactivate)/ }),
    ).toHaveCount(0)
    await expect(page.getByRole('button', { name: 'Hand off to HireHub' })).toHaveCount(0)
  })
})

test.describe('timeline text boxes', () => {
  test.use({ storageState: authFile('recruiter') })

  test('the details box cannot be dragged to a new size', async ({ page }) => {
    await openFirstProspect(page)
    const box = page.getByRole('form', { name: 'Log an activity' }).getByLabel('Details')
    expect(await box.evaluate((e) => getComputedStyle(e).resize)).toBe('none')
  })
})
