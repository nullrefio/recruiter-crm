import { useState } from 'react'
import { Field } from './Field'
import { EmptyState, ErrorState, LoadingState } from './States'
import { StatusBadge } from './StatusBadge'
import { useDebounced } from '../lib/useDebounced'
import { useProspects } from '../lib/queries'
import { enrollableStages } from '../lib/labels'

/** Search prospects by name and tick some. Only prospects in a stage that can be enrolled are tickable. */
export function ProspectPicker({
  selected,
  onChange,
  onlyEnrollable = false,
}: {
  selected: string[]
  onChange: (ids: string[]) => void
  onlyEnrollable?: boolean
}) {
  const [text, setText] = useState('')
  const search = useDebounced(text.trim(), 400)
  const list = useProspects({ pageSize: 10, search: search || undefined })

  const toggle = (id: string) =>
    onChange(selected.includes(id) ? selected.filter((x) => x !== id) : [...selected, id])

  return (
    <div className="stack">
      <Field label="Find prospects by name">
        {(p) => (
          <input {...p} type="search" value={text} onChange={(e) => setText(e.target.value)} />
        )}
      </Field>
      {list.isLoading && <LoadingState />}
      {list.isError && <ErrorState error={list.error} onRetry={() => void list.refetch()} />}
      {list.data && list.data.items.length === 0 && <EmptyState title="No prospects match" />}
      {list.data && list.data.items.length > 0 && (
        <ul className="plain-list" aria-label="Matching prospects">
          {list.data.items.map((p) => {
            const blocked = onlyEnrollable && !enrollableStages.includes(p.stage)
            return (
              <li key={p.prospectId}>
                <label className="checks">
                  <input
                    type="checkbox"
                    disabled={blocked}
                    checked={selected.includes(p.prospectId)}
                    onChange={() => toggle(p.prospectId)}
                  />
                  {p.firstName} {p.lastName} <StatusBadge kind="stage" status={p.stage} />
                  {blocked && <small>cannot be enrolled in this stage</small>}
                </label>
              </li>
            )
          })}
        </ul>
      )}
      {selected.length > 0 && <small>{selected.length} selected</small>}
    </div>
  )
}
