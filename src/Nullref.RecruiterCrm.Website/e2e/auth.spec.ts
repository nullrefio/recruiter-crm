import { accounts, demoPassword, expect, mainNav, signIn, test } from './fixtures'

const SESSION_KEY = 'recruitercrm.session'

test.describe('signed out', () => {
  test('the login page explains itself and links to How it works', async ({ page }) => {
    await page.goto('/login')
    await expect(page.getByRole('heading', { level: 1, name: 'Sign in' })).toBeVisible()
    await expect(page.getByText(/proof of concept/i).first()).toBeVisible()
    await page.getByRole('link', { name: /how Recruiter CRM works/i }).click()
    await expect(page).toHaveURL(/\/how-it-works/)
  })

  test('the sign-in button stays off until both fields are filled', async ({ page }) => {
    await page.goto('/login')
    const button = page.getByRole('button', { name: 'Sign in' }).last()
    await page.getByLabel('Email').fill('')
    await page.getByLabel('Password').fill('')
    await expect(button).toBeDisabled()
    await page.getByLabel('Email').fill(accounts.viewer)
    await expect(button).toBeDisabled()
    await page.getByLabel('Password').fill('x')
    await expect(button).toBeEnabled()
  })

  test('a wrong password is refused with a message and stays on the form', async ({ page }) => {
    await page.goto('/login')
    await page.getByLabel('Email').fill(accounts.viewer)
    await page.getByLabel('Password').fill('not-the-password')
    await page.getByRole('button', { name: 'Sign in' }).last().click()
    await expect(page.getByRole('alert')).toBeVisible()
    await expect(page).toHaveURL(/\/login/)
    await expect(page.getByLabel('Password')).toBeVisible()
    expect(await page.evaluate((k) => localStorage.getItem(k), SESSION_KEY)).toBeNull()
  })

  test('an unknown email gets the same refusal as a wrong password', async ({ page }) => {
    // Different messages would let anyone discover which emails have accounts.
    const message = async (email: string) => {
      await page.goto('/login')
      await page.getByLabel('Email').fill(email)
      await page.getByLabel('Password').fill('not-the-password')
      await page.getByRole('button', { name: 'Sign in' }).last().click()
      return (await page.getByRole('alert').textContent()) ?? ''
    }
    const known = await message(accounts.viewer)
    const unknown = await message('nobody-here@example.com')
    expect(unknown).toBe(known)
  })

  test('a protected page sends you to login and back again after signing in', async ({ page }) => {
    await page.goto('/outbox')
    await expect(page).toHaveURL(/\/login/)
    await page.getByLabel('Email').fill(accounts.teamLead)
    await page.getByLabel('Password').fill(demoPassword)
    await page.getByRole('button', { name: 'Sign in' }).last().click()
    await expect(page).toHaveURL(/\/outbox/)
    await expect(page.getByRole('heading', { level: 1, name: 'Outbox' })).toBeVisible()
  })

  test('a signed-out header offers Sign in and no app links', async ({ page }) => {
    await page.goto('/')
    const nav = mainNav(page)
    await expect(nav.getByRole('link', { name: 'How it works' })).toBeVisible()
    await expect(nav.getByRole('link', { name: 'Prospects' })).toHaveCount(0)
    await expect(page.getByRole('link', { name: 'Sign in' }).first()).toBeVisible()
  })

  test('a corrupt stored session is discarded instead of breaking the app', async ({ page }) => {
    await page.goto('/login')
    await page.evaluate(
      (k) =>
        localStorage.setItem(
          k,
          JSON.stringify({ token: 'garbage', expiresAtUtc: '2999-01-01T00:00:00' }),
        ),
      SESSION_KEY,
    )
    await page.goto('/today')
    await expect(page).toHaveURL(/\/login/)
    await expect(page.getByRole('heading', { level: 1, name: 'Sign in' })).toBeVisible()
    expect(await page.evaluate((k) => localStorage.getItem(k), SESSION_KEY)).toBeNull()
  })

  test('an expired stored session is ignored', async ({ page }) => {
    await page.goto('/login')
    await page.evaluate(
      (k) =>
        localStorage.setItem(
          k,
          JSON.stringify({ token: 'old', expiresAtUtc: '2000-01-01T00:00:00' }),
        ),
      SESSION_KEY,
    )
    await page.goto('/prospects')
    await expect(page).toHaveURL(/\/login/)
  })

  test('the theme toggle flips and is remembered after a reload', async ({ page }) => {
    await page.goto('/')
    const toggle = page.locator('.theme-toggle')
    const before = await toggle.getAttribute('aria-pressed')
    await toggle.click()
    const after = await toggle.getAttribute('aria-pressed')
    expect(after).not.toBe(before)
    await page.reload()
    await expect(page.locator('.theme-toggle')).toHaveAttribute('aria-pressed', after ?? '')
  })
})

test.describe('signing in and out', () => {
  test('every seeded role can sign in and lands on Today', async ({ page }) => {
    for (const email of Object.values(accounts)) {
      await page.context().clearCookies()
      await page.goto('/login')
      await page.evaluate(() => localStorage.clear())
      await signIn(page, email)
      await expect(page).toHaveURL(/\/today/)
    }
  })

  test('sign out returns to login, clears the session and re-locks the app', async ({ page }) => {
    await signIn(page, accounts.recruiter)
    await page.getByRole('button', { name: 'Sign out' }).click()
    await expect(page).toHaveURL(/\/login/)
    expect(await page.evaluate((k) => localStorage.getItem(k), SESSION_KEY)).toBeNull()
    await page.goto('/prospects')
    await expect(page).toHaveURL(/\/login/)
    await page.goBack()
    await expect(page.getByRole('heading', { level: 1, name: 'Prospects' })).toHaveCount(0)
  })

  test('visiting login or the home page while signed in goes to Today', async ({ page }) => {
    await signIn(page, accounts.viewer)
    await page.goto('/login')
    await expect(page).toHaveURL(/\/today/)
    await page.goto('/')
    await expect(page).toHaveURL(/\/today/)
  })

  test('a session cleared in another tab signs this tab out', async ({ page }) => {
    await signIn(page, accounts.recruiter)
    // A storage event only reaches other documents, so clear the session from a second tab.
    const other = await page.context().newPage()
    await other.goto('/login')
    await other.evaluate((k) => localStorage.removeItem(k), SESSION_KEY)
    await other.close()
    // Whatever the app does, it must not show the signed-in page to a signed-out browser.
    await expect(page.getByRole('heading', { level: 1, name: 'Sign in' })).toBeVisible({
      timeout: 10_000,
    })
  })
})
