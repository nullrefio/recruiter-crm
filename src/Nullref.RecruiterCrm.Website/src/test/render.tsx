import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render } from '@testing-library/react'
import type { RenderResult } from '@testing-library/react'
import type { ReactElement } from 'react'
import { MemoryRouter } from 'react-router-dom'
import { AuthContext } from '../auth/auth'
import type { AuthValue } from '../auth/auth'
import type { CurrentUserModel, Permission } from '../lib/api-types'
import { hasAny } from '../lib/permissions'
import { ThemeProvider } from '../lib/theme'

export function makeUser(
  permissions: Permission[],
  overrides: Partial<CurrentUserModel> = {},
): CurrentUserModel {
  return {
    userId: '11111111-1111-1111-1111-111111111111',
    firstName: 'Test',
    lastName: 'Recruiter',
    email: 'test.recruiter@example.com',
    role: 'Recruiter',
    timeZoneId: 'America/New_York',
    permissions,
    ...overrides,
  }
}

export const recruiterPermissions: Permission[] = [
  'ViewOwnProspects',
  'EditProspects',
  'SourceProspects',
  'HandOffProspects',
  'ManageConsent',
  'LogActivity',
  'ManageFollowUps',
  'ViewTemplates',
  'ViewSequences',
  'EnrollProspects',
  'ViewOutbox',
]

export const viewerPermissions: Permission[] = ['ViewOwnProspects']

export const adminPermissions: Permission[] = [
  ...recruiterPermissions,
  'ViewTeamProspects',
  'ViewAllProspects',
  'ManageSuppression',
  'ManageTemplates',
  'ManageSequences',
  'ManageUsers',
  'ManageTeams',
  'ManageSettings',
]

export function authValue(user: CurrentUserModel | null): AuthValue {
  return {
    status: user ? 'ready' : 'signed-out',
    user,
    error: null,
    signIn: async () => {
      throw new Error('signIn is not used in tests')
    },
    signOut: () => {},
    can: (...permissions: Permission[]) => hasAny(user, permissions),
    retry: () => {},
  }
}

export function newTestQueryClient(): QueryClient {
  return new QueryClient({
    defaultOptions: { queries: { retry: false, gcTime: 0 }, mutations: { retry: false } },
  })
}

/** Renders `ui` inside a router, a fresh query cache, the theme, and a fake signed-in user (or none). */
export function renderApp(
  ui: ReactElement,
  options: { user?: CurrentUserModel | null; route?: string } = {},
): RenderResult {
  const user = options.user === undefined ? makeUser(recruiterPermissions) : options.user
  return render(
    <QueryClientProvider client={newTestQueryClient()}>
      <ThemeProvider>
        <AuthContext.Provider value={authValue(user)}>
          <MemoryRouter initialEntries={[options.route ?? '/']}>{ui}</MemoryRouter>
        </AuthContext.Provider>
      </ThemeProvider>
    </QueryClientProvider>,
  )
}
