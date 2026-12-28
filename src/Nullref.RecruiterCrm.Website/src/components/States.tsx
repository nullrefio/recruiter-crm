import type { ReactNode } from 'react'
import { ApiError, errorMessage } from '../lib/api'

export function LoadingState({ label = 'Loading' }: { label?: string }) {
  return (
    <div className="state" role="status" aria-live="polite">
      <span className="spinner" aria-hidden="true" />
      <span>{label}...</span>
    </div>
  )
}

/** A failed load. It shows the real reason and a retry; it never falls back to made-up data. */
export function ErrorState({
  error,
  onRetry,
  title = 'Could not load this',
}: {
  error: unknown
  onRetry?: () => void
  title?: string
}) {
  return (
    <div className="state state-error" role="alert">
      <strong>{title}</strong>
      <span>{errorMessage(error)}</span>
      {onRetry && (
        <button type="button" className="btn" onClick={onRetry}>
          Try again
        </button>
      )}
    </div>
  )
}

export function EmptyState({
  title,
  children,
  heading = false,
}: {
  title: string
  children?: ReactNode
  /** Make the title the page's level-1 heading (for a page that is nothing but this message). */
  heading?: boolean
}) {
  return (
    <div className="state state-empty">
      {heading ? <h1 className="state-title">{title}</h1> : <strong>{title}</strong>}
      {children && <span>{children}</span>}
    </div>
  )
}

/** An error from a button press, shown next to the button. */
export function InlineError({ error }: { error: unknown }) {
  if (!error) return null
  // A 422 can name several fields (an unknown merge field, a bad step): show every message.
  const lines =
    error instanceof ApiError && error.status === 422
      ? [...new Set(Object.values(error.fieldErrors).flat())]
      : []
  if (lines.length > 1) {
    return (
      <ul className="inline-error" role="alert">
        {lines.map((line) => (
          <li key={line}>{line}</li>
        ))}
      </ul>
    )
  }
  return (
    <p className="inline-error" role="alert">
      {errorMessage(error)}
    </p>
  )
}

export function Notice({
  tone = 'info',
  children,
}: {
  tone?: 'info' | 'warning'
  children: ReactNode
}) {
  return <div className={`notice notice-${tone}`}>{children}</div>
}
