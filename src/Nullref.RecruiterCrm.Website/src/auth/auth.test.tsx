import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { act, render, screen, waitFor } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { makeUser, recruiterPermissions } from '../test/render'
import { AuthProvider, useAuth } from './auth'

vi.mock('../lib/api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../lib/api')>()
  return { ...actual, api: { me: vi.fn() } }
})
import { api, setAuthToken } from '../lib/api'

const KEY = 'recruitercrm.session'
const future = '2999-01-01T00:00:00'

function store(token: string) {
  window.localStorage.setItem(KEY, JSON.stringify({ token, expiresAtUtc: future }))
}

/** What a browser does when another tab changes localStorage: the event reaches this document only. */
function otherTabChangedStorage() {
  act(() => {
    window.dispatchEvent(
      new StorageEvent('storage', { key: KEY, storageArea: window.localStorage }),
    )
  })
}

function Probe() {
  const { status, user } = useAuth()
  return (
    <p>
      {status}:{user?.firstName ?? 'nobody'}
    </p>
  )
}

function renderProvider() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return render(
    <QueryClientProvider client={client}>
      <AuthProvider>
        <Probe />
      </AuthProvider>
    </QueryClientProvider>,
  )
}

describe('AuthProvider and the other tabs', () => {
  beforeEach(() => {
    window.localStorage.clear()
    vi.mocked(api.me).mockResolvedValue(makeUser(recruiterPermissions, { firstName: 'Priya' }))
  })

  afterEach(() => {
    setAuthToken(null)
    vi.clearAllMocks()
  })

  it('starts signed in from a stored session', async () => {
    store('token-a')
    renderProvider()
    expect(await screen.findByText('ready:Priya')).toBeInTheDocument()
  })

  it('signs this tab out when another tab removes the session', async () => {
    store('token-a')
    renderProvider()
    await screen.findByText('ready:Priya')

    window.localStorage.removeItem(KEY)
    otherTabChangedStorage()

    expect(await screen.findByText('signed-out:nobody')).toBeInTheDocument()
  })

  it('follows another tab that signed in as a different person', async () => {
    store('token-a')
    renderProvider()
    await screen.findByText('ready:Priya')
    vi.mocked(api.me).mockResolvedValue(makeUser(recruiterPermissions, { firstName: 'Riley' }))

    store('token-b')
    otherTabChangedStorage()

    expect(await screen.findByText('ready:Riley')).toBeInTheDocument()
  })

  it('ignores storage changes that are not the session', async () => {
    store('token-a')
    renderProvider()
    await screen.findByText('ready:Priya')

    act(() => {
      window.dispatchEvent(
        new StorageEvent('storage', {
          key: 'recruitercrm.theme',
          storageArea: window.localStorage,
        }),
      )
    })

    await waitFor(() => expect(screen.getByText('ready:Priya')).toBeInTheDocument())
  })
})
