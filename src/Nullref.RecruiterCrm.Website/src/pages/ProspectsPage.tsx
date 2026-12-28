import { useState } from 'react'
import type { FormEvent } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { useAuth } from '../auth/auth'
import { EnrollBar, EnrollmentResults } from '../components/EnrollBar'
import { Field } from '../components/Field'
import { PageHeader } from '../components/PageHeader'
import { Pager } from '../components/Pager'
import { StatusBadge } from '../components/StatusBadge'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import type { EnrollmentResultModel, ProspectStage } from '../lib/api-types'
import { formatDate } from '../lib/format'
import { prospectStages, stageLabels } from '../lib/labels'
import { prospectScope } from '../lib/permissions'
import { useProspects, useUsers } from '../lib/queries'

const PAGE_SIZE = 25
const scopeText = {
  all: 'You can see every prospect.',
  team: "You can see your own prospects and your team's.",
  own: 'You can see the prospects you own.',
  none: 'You cannot see any prospects.',
} as const

function isStage(value: string | null): value is ProspectStage {
  return value !== null && (prospectStages as string[]).includes(value)
}

export default function ProspectsPage() {
  const { user, can } = useAuth()
  const [params, setParams] = useSearchParams()
  const stageParam = params.get('stage')
  const stage = isStage(stageParam) ? stageParam : ''
  const owner = params.get('owner') ?? ''
  const search = params.get('q') ?? ''
  const page = Math.max(1, Number(params.get('page') ?? '1') || 1)

  const [draft, setDraft] = useState(search)
  const [selected, setSelected] = useState<string[]>([])
  const [enrolled, setEnrolled] = useState<EnrollmentResultModel[] | null>(null)

  const users = useUsers()
  const list = useProspects({
    pageNumber: page,
    pageSize: PAGE_SIZE,
    search: search || undefined,
    stageFilter: stage ? [stage] : undefined,
    ownerFilter: owner ? [owner] : undefined,
  })

  function update(next: Record<string, string>) {
    const copy = new URLSearchParams(params)
    for (const [k, v] of Object.entries(next)) {
      if (v) copy.set(k, v)
      else copy.delete(k)
    }
    if (!('page' in next)) copy.delete('page')
    setParams(copy)
    setSelected([])
  }

  function applySearch(event: FormEvent) {
    event.preventDefault()
    update({ q: draft.trim() })
  }

  const canEnrol = can('EnrollProspects') && can('ViewSequences')
  const toggle = (id: string) =>
    setSelected((s) => (s.includes(id) ? s.filter((x) => x !== id) : [...s, id]))

  return (
    <>
      <PageHeader title="Prospects" subtitle={scopeText[prospectScope(user)]} />

      <form
        className="panel row"
        onSubmit={applySearch}
        role="search"
        aria-label="Filter prospects"
      >
        <Field label="Search by name">
          {(p) => (
            <input {...p} type="search" value={draft} onChange={(e) => setDraft(e.target.value)} />
          )}
        </Field>
        <Field label="Stage">
          {(p) => (
            <select {...p} value={stage} onChange={(e) => update({ stage: e.target.value })}>
              <option value="">All stages</option>
              {prospectStages.map((s) => (
                <option key={s} value={s}>
                  {stageLabels[s]}
                </option>
              ))}
            </select>
          )}
        </Field>
        <Field label="Owner">
          {(p) => (
            <select {...p} value={owner} onChange={(e) => update({ owner: e.target.value })}>
              <option value="">All owners</option>
              {users.data?.items.map((u) => (
                <option key={u.userId} value={u.userId}>
                  {u.firstName} {u.lastName}
                </option>
              ))}
            </select>
          )}
        </Field>
        <button type="submit" className="btn btn-primary">
          Search
        </button>
        {(stage || owner || search) && (
          <button
            type="button"
            className="btn"
            onClick={() => {
              setDraft('')
              update({ stage: '', owner: '', q: '' })
            }}
          >
            Clear filters
          </button>
        )}
      </form>
      {users.isError && (
        <ErrorState
          title="Could not load the owner list"
          error={users.error}
          onRetry={() => void users.refetch()}
        />
      )}

      {canEnrol && selected.length > 0 && (
        <EnrollBar
          prospectIds={selected}
          onDone={(results) => {
            setEnrolled(results)
            setSelected([])
          }}
        />
      )}

      {enrolled && <EnrollmentResults results={enrolled} onDismiss={() => setEnrolled(null)} />}

      <div className="stack" style={{ marginTop: '1rem' }}>
        {list.isLoading && <LoadingState label="Loading prospects" />}
        {list.isError && <ErrorState error={list.error} onRetry={() => void list.refetch()} />}
        {list.data && list.data.items.length === 0 && list.data.totalItems > 0 && (
          <EmptyState title="That page is past the end">
            There{' '}
            {list.data.totalItems === 1 ? 'is 1 result' : `are ${list.data.totalItems} results`} on{' '}
            {list.data.totalPages === 1 ? '1 page' : `${list.data.totalPages} pages`}.{' '}
            <button type="button" className="btn btn-small" onClick={() => update({ page: '1' })}>
              Back to the first page
            </button>
          </EmptyState>
        )}
        {list.data && list.data.items.length === 0 && list.data.totalItems === 0 && (
          <EmptyState title="No prospects match">
            {stage || owner || search ? (
              'Try clearing a filter.'
            ) : can('SourceProspects') ? (
              <>
                You have no prospects yet. <Link to="/sourcing">Find some in Sourcing</Link>.
              </>
            ) : (
              'There are no prospects in your view yet.'
            )}
          </EmptyState>
        )}
        {list.data && list.data.items.length > 0 && (
          <>
            <div className="table-wrap">
              <table>
                <caption className="sr-only">Prospects</caption>
                <thead>
                  <tr>
                    {canEnrol && <th scope="col">Select</th>}
                    <th scope="col">Name</th>
                    <th scope="col">Stage</th>
                    <th scope="col">Specialty</th>
                    <th scope="col">Location</th>
                    <th scope="col">Owner</th>
                    <th scope="col">Stage changed</th>
                  </tr>
                </thead>
                <tbody>
                  {list.data.items.map((p) => (
                    <tr key={p.prospectId}>
                      {canEnrol && (
                        <td>
                          <input
                            type="checkbox"
                            aria-label={`Select ${p.firstName} ${p.lastName}`}
                            checked={selected.includes(p.prospectId)}
                            onChange={() => toggle(p.prospectId)}
                          />
                        </td>
                      )}
                      <td>
                        <Link to={`/prospects/${p.prospectId}`}>
                          {p.firstName} {p.lastName}
                        </Link>
                        {p.profession && <small> {p.profession}</small>}
                      </td>
                      <td>
                        <StatusBadge kind="stage" status={p.stage} />
                      </td>
                      <td>{p.specialty ?? ''}</td>
                      <td>{[p.city, p.stateCode].filter(Boolean).join(', ')}</td>
                      <td>{p.ownerName}</td>
                      <td>{formatDate(p.stageChangedTimestamp)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <Pager
              pageNumber={list.data.pageNumber}
              totalPages={list.data.totalPages}
              totalItems={list.data.totalItems}
              onPage={(n) => update({ page: String(n) })}
            />
          </>
        )}
      </div>
    </>
  )
}
