import { useEffect, useId, useRef } from 'react'
import type { ReactNode } from 'react'
import { InlineError } from './States'

/**
 * A confirmation for an action that cannot be taken back. `consequence` must say what really
 * happens (not "Are you sure?"). Escape cancels, focus starts on Cancel so Enter does not confirm by
 * accident, and the confirm button is disabled while the request runs.
 */
export function ConfirmDialog({
  title,
  consequence,
  confirmLabel,
  busy = false,
  error,
  danger = false,
  onConfirm,
  onCancel,
  children,
}: {
  title: string
  consequence: ReactNode
  confirmLabel: string
  busy?: boolean
  error?: unknown
  danger?: boolean
  onConfirm: () => void
  onCancel: () => void
  children?: ReactNode
}) {
  const titleId = useId()
  const descId = useId()
  const cancelRef = useRef<HTMLButtonElement>(null)

  useEffect(() => {
    cancelRef.current?.focus()
    const onKey = (event: KeyboardEvent) => {
      if (event.key === 'Escape') onCancel()
    }
    document.addEventListener('keydown', onKey)
    return () => document.removeEventListener('keydown', onKey)
  }, [onCancel])

  return (
    <div className="overlay">
      <div
        className="dialog"
        role="dialog"
        aria-modal="true"
        aria-labelledby={titleId}
        aria-describedby={descId}
      >
        <h2 id={titleId}>{title}</h2>
        <div id={descId} className="dialog-body">
          {consequence}
        </div>
        {children}
        <InlineError error={error} />
        <div className="dialog-actions">
          <button type="button" className="btn" ref={cancelRef} onClick={onCancel} disabled={busy}>
            Cancel
          </button>
          <button
            type="button"
            className={danger ? 'btn btn-danger' : 'btn btn-primary'}
            onClick={onConfirm}
            disabled={busy}
          >
            {busy ? 'Working...' : confirmLabel}
          </button>
        </div>
      </div>
    </div>
  )
}
