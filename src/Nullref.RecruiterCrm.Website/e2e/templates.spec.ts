import { authFile, expect, stamp, test } from './fixtures'

test.describe('Templates as a team lead', () => {
  test.use({ storageState: authFile('teamLead') })

  test('lists templates and filters by channel', async ({ page }) => {
    await page.goto('/templates')
    const list = page.getByRole('region', { name: 'Templates' })
    await expect(list.getByRole('button').first()).toBeVisible()
    await expect(page.getByText('Choose a template')).toBeVisible()
    await page.getByLabel('Channel').selectOption('Email')
    await expect(list.locator('li').first()).toBeVisible()
    for (const t of await list.locator('li small').allTextContents()) {
      expect(t).toMatch(/email/i)
    }
  })

  test('opening a template shows an editor, merge fields and a live preview', async ({ page }) => {
    await page.goto('/templates')
    await page.getByRole('region', { name: 'Templates' }).getByRole('button').first().click()
    await expect(page.getByRole('form', { name: 'Template editor' })).toBeVisible()
    await expect(page.getByRole('heading', { name: 'Edit template' })).toBeVisible()
    await expect(page.getByRole('heading', { name: 'Merge fields' })).toBeVisible()
    const preview = page.getByTestId('preview-body')
    await expect(preview).toBeVisible()
    await expect(preview).not.toContainText('{{')
    await expect(preview).not.toBeEmpty()
  })

  test('the channel of an existing template cannot be changed', async ({ page }) => {
    await page.goto('/templates')
    await page.getByRole('region', { name: 'Templates' }).getByRole('button').first().click()
    await expect(
      page.getByRole('form', { name: 'Template editor' }).getByLabel('Channel'),
    ).toBeDisabled()
  })

  test('typing an unknown merge field warns before saving, and the server refuses it', async ({
    page,
  }) => {
    await page.goto('/templates')
    await page.getByRole('button', { name: 'New template' }).click()
    const form = page.getByRole('form', { name: 'Template editor' })
    await form.getByLabel('Name').fill(stamp('e2e bad'))
    await form.getByLabel('Message', { exact: true }).fill('Hello {{not_a_field}}')
    await expect(form.getByText('Not a merge field: {{not_a_field}}')).toBeVisible()
    await form.getByRole('button', { name: 'Create template' }).click()
    await expect(form.getByRole('alert')).toBeVisible()
    await expect(page.getByRole('heading', { name: 'New template' })).toBeVisible()
  })

  test('a stray brace is flagged', async ({ page }) => {
    await page.goto('/templates')
    await page.getByRole('button', { name: 'New template' }).click()
    await page.getByLabel('Message', { exact: true }).fill('Hi {{ there')
    await expect(page.getByText(/stray/)).toBeVisible()
  })

  test('an email-only field cannot be inserted into a text template', async ({ page }) => {
    await page.goto('/templates')
    await page.getByRole('button', { name: 'New template' }).click()
    const emailOnly = page
      .getByRole('region', { name: 'Merge fields' })
      .locator('li')
      .filter({ hasText: 'Email only' })
    test.skip((await emailOnly.count()) === 0, 'No email-only merge fields')
    await expect(emailOnly.first().getByRole('button', { name: /^Insert/ })).toBeDisabled()
  })

  test('creates a text template, previews it, counts segments, then retires it', async ({
    page,
  }) => {
    await page.goto('/templates')
    await page.getByRole('button', { name: 'New template' }).click()
    const form = page.getByRole('form', { name: 'Template editor' })
    const name = stamp('e2e text')
    await expect(form.getByRole('button', { name: 'Create template' })).toBeDisabled()
    await form.getByLabel('Name').fill(name)
    await form
      .getByLabel('Message', { exact: true })
      .fill('Hi {{first_name}}, this is an e2e test.')
    await expect(form.getByText(/characters, about 1 text segment/)).toBeVisible()
    await expect(form.getByText('Uses: {{first_name}}')).toBeVisible()
    await expect(page.getByTestId('preview-body')).not.toContainText('{{first_name}}')
    await form.getByRole('button', { name: 'Create template' }).click()

    await expect(page.getByRole('heading', { name: 'Edit template' })).toBeVisible()
    await expect(page.getByRole('region', { name: 'Templates' }).getByText(name)).toBeVisible()

    await page.getByLabel('Active (can be chosen in a sequence)').uncheck()
    await page.getByRole('button', { name: 'Save changes' }).click()
    await expect(
      page.getByRole('region', { name: 'Templates' }).locator('li').filter({ hasText: name }),
    ).toContainText('inactive')
  })

  test('Insert puts the merge field into the message', async ({ page }) => {
    await page.goto('/templates')
    await page.getByRole('button', { name: 'New template' }).click()
    const body = page.getByLabel('Message', { exact: true })
    await body.fill('Hello ')
    await page.getByRole('button', { name: 'Insert {{first_name}}' }).click()
    await expect(body).toHaveValue(/Hello .*\{\{first_name\}\}/)
  })

  test('the preview can be filled in with a real prospect', async ({ page }) => {
    await page.goto('/templates')
    await page.getByRole('region', { name: 'Templates' }).getByRole('button').first().click()
    const select = page.getByLabel('Preview as')
    await expect.poll(() => select.locator('option').count()).toBeGreaterThan(1)
    await select.selectOption({ index: 1 })
    await expect(page.getByText('Filled in with the chosen prospect.')).toBeVisible()
  })

  test('the message box cannot be resized', async ({ page }) => {
    await page.goto('/templates')
    await page.getByRole('button', { name: 'New template' }).click()
    const box = page.getByLabel('Message', { exact: true })
    expect(await box.evaluate((e) => getComputedStyle(e).resize)).toBe('none')
  })
})

test.describe('Templates as a viewer', () => {
  test.use({ storageState: authFile('viewer') })

  test('can read a template but not change it', async ({ page }) => {
    await page.goto('/templates')
    await expect(page.getByRole('button', { name: 'New template' })).toHaveCount(0)
    await page.getByRole('region', { name: 'Templates' }).getByRole('button').first().click()
    await expect(page.getByText('Your role can view templates but not change them.')).toBeVisible()
    await expect(page.getByRole('button', { name: 'Save changes' })).toHaveCount(0)
    await expect(page.getByRole('button', { name: /^Insert/ })).toHaveCount(0)
    await expect(page.getByLabel('Message', { exact: true })).toBeDisabled()
  })
})
