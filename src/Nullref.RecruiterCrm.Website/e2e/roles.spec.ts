import { expect, test } from '@playwright/test'
import { accounts, signIn } from './fixtures'

test('a viewer sees no admin or sourcing navigation', async ({ page }) => {
  await signIn(page, accounts.viewer)
  const nav = page.getByRole('navigation', { name: 'Main' })
  await expect(nav.getByRole('link', { name: 'Prospects' })).toBeVisible()
  await expect(nav.getByRole('link', { name: 'Admin' })).toHaveCount(0)
  await expect(nav.getByRole('link', { name: 'Sourcing' })).toHaveCount(0)
})

test('an admin sees the admin area', async ({ page }) => {
  await signIn(page, accounts.admin)
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Admin' }).click()
  await expect(page.getByRole('heading', { level: 1, name: 'Admin' })).toBeVisible()
})
