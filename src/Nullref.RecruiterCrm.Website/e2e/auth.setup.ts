import { test as setup } from '@playwright/test'
import { accounts, authFile, roles, signIn } from './fixtures'

// Signs in once per role through the real login form and saves the browser state, so the other
// specs start already signed in. Needs the API running with the demo seed.
for (const role of roles) {
  setup(`sign in as ${role}`, async ({ page }) => {
    await signIn(page, accounts[role])
    await page.context().storageState({ path: authFile(role) })
  })
}
