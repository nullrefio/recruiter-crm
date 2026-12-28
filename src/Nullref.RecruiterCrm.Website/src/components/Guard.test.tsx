import { render, screen } from '@testing-library/react'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { describe, expect, it } from 'vitest'
import { AuthContext } from '../auth/auth'
import type { AuthValue } from '../auth/auth'
import { authValue, makeUser, viewerPermissions } from '../test/render'
import { Guard } from './Guard'

function renderGuard(value: AuthValue, anyOf: Parameters<typeof Guard>[0]['anyOf']) {
  return render(
    <AuthContext.Provider value={value}>
      <MemoryRouter initialEntries={['/secret']}>
        <Routes>
          <Route path="/login" element={<p>Login screen</p>} />
          <Route
            path="/secret"
            element={
              <Guard anyOf={anyOf}>
                <p>Secret page</p>
              </Guard>
            }
          />
        </Routes>
      </MemoryRouter>
    </AuthContext.Provider>,
  )
}

describe('Guard', () => {
  it('sends a signed-out visitor to the login page without rendering the page', () => {
    renderGuard(authValue(null), [])
    expect(screen.getByText('Login screen')).toBeInTheDocument()
    expect(screen.queryByText('Secret page')).not.toBeInTheDocument()
  })

  it('shows a loading state while the account loads', () => {
    renderGuard({ ...authValue(null), status: 'loading' }, [])
    expect(screen.getByRole('status')).toHaveTextContent(/signing you in/i)
  })

  it('shows the real error, with a retry, when the account cannot be loaded', () => {
    renderGuard({ ...authValue(null), status: 'error', error: new Error('Server is down') }, [])
    expect(screen.getByRole('alert')).toHaveTextContent('Server is down')
    expect(screen.getByRole('button', { name: 'Try again' })).toBeInTheDocument()
  })

  it('refuses a user who lacks the permission, and says so', () => {
    renderGuard(authValue(makeUser(viewerPermissions)), ['SourceProspects'])
    expect(screen.queryByText('Secret page')).not.toBeInTheDocument()
    expect(screen.getByText(/do not have access/i)).toBeInTheDocument()
  })

  it('lets a user with any one of the listed permissions in', () => {
    renderGuard(authValue(makeUser(['ViewOutbox'])), ['ManageUsers', 'ViewOutbox'])
    expect(screen.getByText('Secret page')).toBeInTheDocument()
  })

  it('lets any signed-in user in when no permission is listed', () => {
    renderGuard(authValue(makeUser([])), [])
    expect(screen.getByText('Secret page')).toBeInTheDocument()
  })
})
