import type { ReactNode } from 'react'
import { Navigate, useLocation } from 'react-router-dom'
import { useAuth } from '../auth/auth'
import type { Permission } from '../lib/api-types'
import { EmptyState, ErrorState, LoadingState } from './States'

/**
 * Route gate. Signed out goes to the login page; a user without the permission sees an explanation
 * (the page is not rendered and none of its requests are made).
 */
export function Guard({ anyOf, children }: { anyOf: readonly Permission[]; children: ReactNode }) {
  const { status, can, error, retry } = useAuth()
  const location = useLocation()

  if (status === 'signed-out')
    return <Navigate to="/login" replace state={{ from: location.pathname }} />
  if (status === 'loading') return <LoadingState label="Signing you in" />
  if (status === 'error')
    return <ErrorState error={error} onRetry={retry} title="Could not load your account" />
  if (anyOf.length > 0 && !can(...anyOf)) {
    return (
      <EmptyState title="You do not have access to this page">
        Your role does not include it. Ask an administrator if you need it.
      </EmptyState>
    )
  }
  return <>{children}</>
}
