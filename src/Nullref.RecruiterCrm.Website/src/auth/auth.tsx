import { useQueryClient } from '@tanstack/react-query'
import { createContext, useCallback, useContext, useEffect, useMemo, useRef, useState } from 'react'
import type { ReactNode } from 'react'
import { UNAUTHORIZED_EVENT, api, setAuthToken } from '../lib/api'
import type { CurrentUserModel } from '../lib/api-types'
import { hasAny } from '../lib/permissions'
import type { Permission } from '../lib/api-types'
import { queryKeys, useMe } from '../lib/queries'

/**
 * The one auth source. It owns the token (storage plus `setAuthToken` for the API client), loads
 * `auth/me` for the permission list, and is the only place that signs a user out: on request, and on
 * the API client's UNAUTHORIZED_EVENT (a 401 or invalid token, or a deactivated seat).
 */
const STORAGE_KEY = 'recruitercrm.session'

interface StoredSession {
  token: string
  expiresAtUtc: string
}

function readStored(): StoredSession | null {
  try {
    const raw = window.localStorage.getItem(STORAGE_KEY)
    if (!raw) return null
    const parsed = JSON.parse(raw) as StoredSession
    if (!parsed?.token) return null
    // The API reports the expiry as a UTC LocalDateTime without a zone mark.
    const expires = Date.parse(
      parsed.expiresAtUtc.endsWith('Z') ? parsed.expiresAtUtc : `${parsed.expiresAtUtc}Z`,
    )
    if (!Number.isNaN(expires) && expires < Date.now()) return null
    return parsed
  } catch {
    return null
  }
}

function store(session: StoredSession | null): void {
  try {
    if (session) window.localStorage.setItem(STORAGE_KEY, JSON.stringify(session))
    else window.localStorage.removeItem(STORAGE_KEY)
  } catch {
    // Private mode: the session lasts for this page load only.
  }
}

export type AuthStatus = 'signed-out' | 'loading' | 'ready' | 'error'

export interface AuthValue {
  status: AuthStatus
  user: CurrentUserModel | null
  /** Set when `auth/me` failed for a reason other than being signed out (the server is down). */
  error: Error | null
  signIn: (email: string, password: string) => Promise<CurrentUserModel>
  signOut: () => void
  can: (...permissions: Permission[]) => boolean
  retry: () => void
}

// Exported so tests can provide a signed-in user without a network.
// eslint-disable-next-line react-refresh/only-export-components
export const AuthContext = createContext<AuthValue | null>(null)

export function AuthProvider({ children }: { children: ReactNode }) {
  const queryClient = useQueryClient()
  const [token, setToken] = useState<string | null>(() => {
    const stored = readStored()
    setAuthToken(stored?.token ?? null)
    return stored?.token ?? null
  })

  const me = useMe(token !== null)

  const signOut = useCallback(() => {
    setAuthToken(null)
    store(null)
    setToken(null)
    queryClient.clear()
  }, [queryClient])

  useEffect(() => {
    window.addEventListener(UNAUTHORIZED_EVENT, signOut)
    return () => window.removeEventListener(UNAUTHORIZED_EVENT, signOut)
  }, [signOut])

  // The session lives in localStorage, which every tab shares. A sign-out in another tab removes it
  // (a `storage` event reaches this tab); without this, this tab would keep using its in-memory token
  // until the server refused it.
  const tokenRef = useRef(token)
  useEffect(() => {
    tokenRef.current = token
  }, [token])
  useEffect(() => {
    function onStorage(event: StorageEvent) {
      if (event.storageArea !== window.localStorage) return
      if (event.key !== null && event.key !== STORAGE_KEY) return
      const stored = readStored()
      if (!stored) {
        signOut()
      } else if (stored.token !== tokenRef.current) {
        setAuthToken(stored.token)
        setToken(stored.token)
        queryClient.clear()
      }
    }
    window.addEventListener('storage', onStorage)
    return () => window.removeEventListener('storage', onStorage)
  }, [signOut, queryClient])

  const signIn = useCallback(
    async (email: string, password: string) => {
      const result = await api.login({ email, password })
      setAuthToken(result.accessToken)
      store({ token: result.accessToken, expiresAtUtc: result.expiresAtUtc })
      try {
        // Load the permissions before the caller navigates, so the first page is not a flash of "no access".
        const user = await queryClient.fetchQuery({ queryKey: queryKeys.me(), queryFn: api.me })
        setToken(result.accessToken)
        return user
      } catch (error) {
        setAuthToken(null)
        store(null)
        throw error
      }
    },
    [queryClient],
  )

  const user = token ? (me.data ?? null) : null
  let status: AuthStatus = 'signed-out'
  if (token) status = user ? 'ready' : me.isError ? 'error' : 'loading'

  const value = useMemo<AuthValue>(
    () => ({
      status,
      user,
      error: token && me.isError ? (me.error as Error) : null,
      signIn,
      signOut,
      can: (...permissions: Permission[]) => hasAny(user, permissions),
      retry: () => void me.refetch(),
    }),
    // `me` changes identity on every render; its fields are what matter.
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [status, user, token, me.isError, me.error, signIn, signOut],
  )

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}

// eslint-disable-next-line react-refresh/only-export-components
export function useAuth(): AuthValue {
  const value = useContext(AuthContext)
  if (!value) throw new Error('useAuth must be used inside AuthProvider')
  return value
}
