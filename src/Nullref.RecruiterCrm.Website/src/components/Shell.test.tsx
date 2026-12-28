import { screen, waitFor } from '@testing-library/react'
import { Route, Routes } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { MessagingStatusModel } from '../lib/api-types'
import { adminPermissions, makeUser, renderApp, viewerPermissions } from '../test/render'
import { Shell } from './Shell'

vi.mock('../lib/api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../lib/api')>()
  return { ...actual, api: { messagingStatus: vi.fn() } }
})
import { api } from '../lib/api'

const logOnly: MessagingStatusModel = {
  smsEnabled: false,
  emailEnabled: false,
  smsProvider: 'LogOnly',
  emailProvider: 'LogOnly',
  smsProviderConfigured: false,
  emailProviderConfigured: false,
  unsubscribeConfigured: false,
  postalAddressConfigured: false,
  notice: 'Nothing is sent.',
}

function renderShell(user = makeUser(viewerPermissions)) {
  return renderApp(
    <Routes>
      <Route element={<Shell />}>
        <Route index element={<p>Home body</p>} />
      </Route>
    </Routes>,
    { user },
  )
}

beforeEach(() => {
  vi.mocked(api.messagingStatus).mockResolvedValue(logOnly)
})

describe('Shell', () => {
  it('hides the nav entries a viewer lacks', () => {
    renderShell()
    const nav = screen.getByRole('navigation', { name: 'Main' })
    expect(nav).toHaveTextContent('Today')
    expect(nav).toHaveTextContent('Prospects')
    expect(nav).not.toHaveTextContent('Sourcing')
    expect(nav).not.toHaveTextContent('Admin')
  })

  it('shows every area to an admin', () => {
    renderShell(makeUser(adminPermissions, { role: 'Admin' }))
    const nav = screen.getByRole('navigation', { name: 'Main' })
    for (const label of [
      'Today',
      'Prospects',
      'Sourcing',
      'Sequences',
      'Templates',
      'Outbox',
      'Admin',
    ]) {
      expect(nav).toHaveTextContent(label)
    }
  })

  it('links the public How it works page from the nav and the footer', () => {
    renderShell()
    expect(screen.getAllByRole('link', { name: 'How it works' })).toHaveLength(2)
  })

  it('states on every page that this is a proof of concept and nothing is sent by default', () => {
    renderShell()
    const footer = screen.getByRole('contentinfo')
    expect(footer).toHaveTextContent(/proof of concept/i)
    expect(footer).toHaveTextContent(/no message is actually sent/i)
  })

  it('says log-only mode from the API status, not from a guess', async () => {
    renderShell()
    expect(await screen.findByText(/Log-only mode: nothing is actually sent/)).toBeInTheDocument()
  })

  it('says real sending is on when the API says so', async () => {
    vi.mocked(api.messagingStatus).mockResolvedValue({
      ...logOnly,
      smsEnabled: true,
      smsProvider: 'Twilio',
    })
    renderShell()
    expect(
      await screen.findByText(/Real sending is switched on: text via Twilio/),
    ).toBeInTheDocument()
  })

  it('admits when the status cannot be loaded instead of claiming log-only', async () => {
    vi.mocked(api.messagingStatus).mockRejectedValue(new Error('down'))
    renderShell()
    await waitFor(() =>
      expect(screen.getByText(/Messaging status is unavailable/)).toBeInTheDocument(),
    )
    expect(screen.queryByText(/Log-only mode/)).not.toBeInTheDocument()
  })

  it('offers sign in, not a user name, when signed out', () => {
    renderApp(
      <Routes>
        <Route element={<Shell />}>
          <Route index element={<p>Home body</p>} />
        </Route>
      </Routes>,
      { user: null },
    )
    expect(screen.getByRole('link', { name: 'Sign in' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Sign out' })).not.toBeInTheDocument()
    expect(api.messagingStatus).not.toHaveBeenCalled()
  })
})
