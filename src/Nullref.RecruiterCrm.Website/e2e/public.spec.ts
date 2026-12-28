import { expect, test } from '@playwright/test'

test('the home page is public and makes the case, honestly', async ({ page }) => {
  await page.goto('/')
  await expect(page.getByRole('heading', { level: 1 })).toContainText('Keep every message defensible')
  await expect(page.getByRole('heading', { name: 'Where it stands today' })).toBeVisible()
  await expect(page.getByText(/nothing is sent by default/i).first()).toBeVisible()
  await page.getByRole('link', { name: 'See how it works' }).first().click()
  await expect(page).toHaveURL(/\/how-it-works/)
})

test('How it works is public and states the proof-of-concept position', async ({ page }) => {
  await page.goto('/how-it-works')
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible()
  await expect(page.getByText(/proof of concept/i).first()).toBeVisible()
  await expect(
    page.getByText(/by default,? (nothing|no message) is actually sent/i).first(),
  ).toBeVisible()
})

test('a signed-out visitor is sent to the login page', async ({ page }) => {
  await page.goto('/prospects')
  await expect(page).toHaveURL(/\/login/)
})
