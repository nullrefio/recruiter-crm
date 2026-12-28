import { useState } from 'react'
import type { FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { ConfirmDialog } from '../components/ConfirmDialog'
import { Field } from '../components/Field'
import { PageHeader } from '../components/PageHeader'
import { Pager } from '../components/Pager'
import { EmptyState, ErrorState, InlineError, LoadingState, Notice } from '../components/States'
import type {
  PagedResponse,
  SavedSearchModel,
  SourcedProspectResultModel,
  SourcedProviderModel,
} from '../lib/api-types'
import { formatDateTime, formatPhone } from '../lib/format'
import {
  useAddSourced,
  useCreateSavedSearch,
  useDeleteSavedSearch,
  useRunSavedSearch,
  useSavedSearches,
  useSourcingSearch,
} from '../lib/queries'
import { buildQuery, describeForm, emptyForm, formFromQuery, hasCriteria } from '../lib/sourcing'
import type { SearchForm } from '../lib/sourcing'

const MAX_ADD = 50

function ResultsTable({
  data,
  selected,
  onToggle,
}: {
  data: PagedResponse<SourcedProviderModel>
  selected: string[]
  onToggle: (npi: string) => void
}) {
  return (
    <div className="table-wrap">
      <table>
        <caption className="sr-only">Registry results</caption>
        <thead>
          <tr>
            <th scope="col">Add</th>
            <th scope="col">Name</th>
            <th scope="col">NPI</th>
            <th scope="col">Specialty</th>
            <th scope="col">Practice</th>
            <th scope="col">Practice phone</th>
            <th scope="col">Distance</th>
          </tr>
        </thead>
        <tbody>
          {data.items.map((r) => (
            <tr key={r.npi}>
              <td>
                {r.isAlreadyProspect ? (
                  <span className="badge tone-muted">Already a prospect</span>
                ) : (
                  <input
                    type="checkbox"
                    aria-label={`Select ${r.firstName} ${r.lastName}`}
                    checked={selected.includes(r.npi)}
                    onChange={() => onToggle(r.npi)}
                  />
                )}
              </td>
              <td>
                {r.existingProspectId ? (
                  <Link to={`/prospects/${r.existingProspectId}`}>
                    {r.firstName} {r.lastName}
                  </Link>
                ) : (
                  `${r.firstName} ${r.lastName}`
                )}
                {r.credential && <small> {r.credential}</small>}
              </td>
              <td className="mono">{r.npi}</td>
              <td>{r.primaryTaxonomy ?? ''}</td>
              <td>{[r.practiceCity, r.practiceState].filter(Boolean).join(', ')}</td>
              <td>{r.practicePhone ? formatPhone(r.practicePhone) : ''}</td>
              <td>{r.distanceMiles != null ? `${r.distanceMiles.toFixed(1)} mi` : ''}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}

export default function SourcingPage() {
  const [form, setForm] = useState<SearchForm>(emptyForm)
  const [submitted, setSubmitted] = useState<SearchForm | null>(null)
  const [page, setPage] = useState(1)
  const [savedRun, setSavedRun] = useState<{
    search: SavedSearchModel
    page: number
    data: PagedResponse<SourcedProviderModel>
  } | null>(null)
  const [selected, setSelected] = useState<string[]>([])
  const [importPhone, setImportPhone] = useState(false)
  const [added, setAdded] = useState<SourcedProspectResultModel[] | null>(null)
  const [saveName, setSaveName] = useState('')
  const [deleting, setDeleting] = useState<SavedSearchModel | null>(null)

  const search = useSourcingSearch(submitted ? buildQuery(submitted, page) : null)
  const saved = useSavedSearches()
  const add = useAddSourced()
  const createSaved = useCreateSavedSearch()
  const deleteSaved = useDeleteSavedSearch()
  const runSaved = useRunSavedSearch()

  const set = <K extends keyof SearchForm>(key: K, value: SearchForm[K]) =>
    setForm((f) => ({ ...f, [key]: value }))

  function submit(event: FormEvent) {
    event.preventDefault()
    setSavedRun(null)
    setSelected([])
    setAdded(null)
    setPage(1)
    setSubmitted(form)
  }

  function run(searchModel: SavedSearchModel, pageNumber = 1) {
    setSelected([])
    setAdded(null)
    setForm(formFromQuery(searchModel.query))
    runSaved.mutate(
      { id: searchModel.savedSearchId, pageNumber },
      { onSuccess: (data) => setSavedRun({ search: searchModel, page: pageNumber, data }) },
    )
  }

  const showingSaved = savedRun !== null
  const results = showingSaved ? savedRun.data : search.data
  const toggle = (npi: string) =>
    setSelected((s) => (s.includes(npi) ? s.filter((x) => x !== npi) : [...s, npi]))

  function addSelected() {
    add.mutate(
      { npiList: selected, importPracticePhone: importPhone },
      {
        onSuccess: (r) => {
          setAdded(r.items)
          setSelected([])
          // Rows just added now read "Already a prospect": reload the saved-search page that was showing.
          if (savedRun) run(savedRun.search, savedRun.page)
        },
      },
    )
  }

  return (
    <>
      <PageHeader
        title="Sourcing"
        subtitle="Search the public provider registry (NpiData) and add the clinicians you want as prospects."
      />
      <div className="grid grid-2">
        <div className="stack">
          <form className="panel stack" onSubmit={submit} aria-label="Registry search">
            <div className="row">
              <Field label="Last name">
                {(p) => (
                  <input
                    {...p}
                    value={form.lastName}
                    onChange={(e) => set('lastName', e.target.value)}
                  />
                )}
              </Field>
              <Field label="First name">
                {(p) => (
                  <input
                    {...p}
                    value={form.firstName}
                    onChange={(e) => set('firstName', e.target.value)}
                  />
                )}
              </Field>
            </div>
            <div className="row">
              <Field label="Specialty" hint="For example family medicine">
                {(p) => (
                  <input
                    {...p}
                    value={form.specialty}
                    onChange={(e) => set('specialty', e.target.value)}
                  />
                )}
              </Field>
              <Field label="Credentials" hint="Comma separated, for example MD, DO">
                {(p) => (
                  <input
                    {...p}
                    value={form.credentials}
                    onChange={(e) => set('credentials', e.target.value)}
                  />
                )}
              </Field>
            </div>
            <div className="row">
              <Field label="States" hint="Two-letter codes, comma separated">
                {(p) => (
                  <input
                    {...p}
                    value={form.states}
                    onChange={(e) => set('states', e.target.value)}
                  />
                )}
              </Field>
              <Field label="City">
                {(p) => (
                  <input {...p} value={form.city} onChange={(e) => set('city', e.target.value)} />
                )}
              </Field>
              <Field label="Practice ZIP">
                {(p) => (
                  <input
                    {...p}
                    value={form.postalCode}
                    onChange={(e) => set('postalCode', e.target.value)}
                  />
                )}
              </Field>
            </div>
            <fieldset>
              <legend>Distance from a ZIP code</legend>
              <div className="row">
                <Field label="Near ZIP">
                  {(p) => (
                    <input
                      {...p}
                      value={form.nearPostalCode}
                      onChange={(e) => set('nearPostalCode', e.target.value)}
                    />
                  )}
                </Field>
                <Field label="Radius (miles)" hint="Up to 100">
                  {(p) => (
                    <input
                      {...p}
                      type="number"
                      min={1}
                      max={100}
                      value={form.radiusMiles}
                      onChange={(e) => set('radiusMiles', e.target.value)}
                    />
                  )}
                </Field>
              </div>
            </fieldset>
            <div className="row">
              <Field label="Taxonomy codes" hint="Comma separated">
                {(p) => (
                  <input
                    {...p}
                    value={form.taxonomies}
                    onChange={(e) => set('taxonomies', e.target.value)}
                  />
                )}
              </Field>
              <label className="checks">
                <input
                  type="checkbox"
                  checked={form.primaryTaxonomyOnly}
                  onChange={(e) => set('primaryTaxonomyOnly', e.target.checked)}
                />
                Primary taxonomy only
              </label>
            </div>
            <div className="row">
              <button type="submit" className="btn btn-primary" disabled={!hasCriteria(form)}>
                Search
              </button>
              <button type="button" className="btn" onClick={() => setForm(emptyForm)}>
                Reset
              </button>
            </div>
            {!hasCriteria(form) && <small>Enter at least one criterion to search.</small>}
          </form>

          {hasCriteria(form) && (
            <form
              className="panel row"
              aria-label="Save this search"
              onSubmit={(e) => {
                e.preventDefault()
                createSaved.mutate(
                  { name: (saveName || describeForm(form)).trim(), query: buildQuery(form) },
                  { onSuccess: () => setSaveName('') },
                )
              }}
            >
              <Field label="Save this search as">
                {(p) => (
                  <input
                    {...p}
                    value={saveName}
                    placeholder={describeForm(form)}
                    onChange={(e) => setSaveName(e.target.value)}
                  />
                )}
              </Field>
              <button
                type="submit"
                className="btn"
                disabled={createSaved.isPending || !(saveName || describeForm(form)).trim()}
              >
                Save search
              </button>
              <InlineError error={createSaved.error} />
            </form>
          )}
        </div>

        <section className="panel" aria-labelledby="saved-h">
          <h2 id="saved-h">Saved searches</h2>
          {saved.isLoading && <LoadingState />}
          {saved.isError && <ErrorState error={saved.error} onRetry={() => void saved.refetch()} />}
          {saved.data && saved.data.items.length === 0 && (
            <EmptyState title="No saved searches">
              Fill in the form and choose Save search to keep one.
            </EmptyState>
          )}
          {saved.data && saved.data.items.length > 0 && (
            <ul className="plain-list">
              {saved.data.items.map((s) => (
                <li key={s.savedSearchId} className="row row-between">
                  <div>
                    <strong>{s.name}</strong>
                    <div>
                      <small>
                        {s.lastRunTimestamp
                          ? `Last run ${formatDateTime(s.lastRunTimestamp)}, ${s.lastResultCount ?? 0} results`
                          : 'Never run'}
                      </small>
                    </div>
                  </div>
                  <div className="row">
                    <button
                      type="button"
                      className="btn btn-small"
                      aria-label={`Run ${s.name}`}
                      disabled={runSaved.isPending}
                      onClick={() => run(s)}
                    >
                      Run
                    </button>
                    <button
                      type="button"
                      className="btn btn-small"
                      aria-label={`Delete ${s.name}`}
                      onClick={() => setDeleting(s)}
                    >
                      Delete
                    </button>
                  </div>
                </li>
              ))}
            </ul>
          )}
          <InlineError error={runSaved.error ?? deleteSaved.error} />
        </section>
      </div>

      <section className="stack" style={{ marginTop: '1rem' }} aria-label="Results">
        {!showingSaved && search.isFetching && !search.data && (
          <LoadingState label="Searching the registry" />
        )}
        {!showingSaved && search.isError && (
          <ErrorState
            title="The search failed"
            error={search.error}
            onRetry={() => void search.refetch()}
          />
        )}
        {!submitted && !showingSaved && (
          <EmptyState title="Search the registry">
            Results appear here. Nothing is added until you select people and confirm.
          </EmptyState>
        )}
        {results && results.items.length === 0 && (
          <EmptyState title="No providers match">Loosen a filter and try again.</EmptyState>
        )}
        {results && results.items.length > 0 && (
          <>
            <ResultsTable data={results} selected={selected} onToggle={toggle} />
            <Pager
              pageNumber={results.pageNumber}
              totalPages={results.totalPages}
              totalItems={results.totalItems}
              onPage={(n) => (savedRun ? run(savedRun.search, n) : setPage(n))}
            />
            <div className="panel stack">
              <label className="checks">
                <input
                  type="checkbox"
                  checked={importPhone}
                  onChange={(e) => setImportPhone(e.target.checked)}
                />
                Also keep the practice phone as a practice line (it is never texted)
              </label>
              <div className="row">
                <button
                  type="button"
                  className="btn btn-primary"
                  disabled={selected.length === 0 || selected.length > MAX_ADD || add.isPending}
                  onClick={addSelected}
                >
                  {add.isPending ? 'Adding...' : `Add ${selected.length} selected as prospects`}
                </button>
                {selected.length > MAX_ADD && <small>Add at most {MAX_ADD} at a time.</small>}
              </div>
              <small>
                Adding re-reads each record from the registry. Anyone already a prospect is
                reported, not changed. Nothing is sent to them.
              </small>
              <InlineError error={add.error} />
            </div>
          </>
        )}
        {added && (
          <Notice>
            <strong>Result</strong>
            <ul aria-label="Add results">
              {added.map((a) => (
                <li key={a.npi}>
                  {a.added ? 'Added' : 'Not added'} <span className="mono">{a.npi}</span>:{' '}
                  {a.message} {a.prospectId && <Link to={`/prospects/${a.prospectId}`}>Open</Link>}
                </li>
              ))}
            </ul>
          </Notice>
        )}
      </section>

      {deleting && (
        <ConfirmDialog
          title="Delete saved search"
          danger
          confirmLabel="Delete saved search"
          busy={deleteSaved.isPending}
          error={deleteSaved.error}
          consequence={
            <p>
              <strong>{deleting.name}</strong> is removed from the saved list for good. Prospects
              already added from it are not affected.
            </p>
          }
          onCancel={() => setDeleting(null)}
          onConfirm={() =>
            deleteSaved.mutate(deleting.savedSearchId, { onSuccess: () => setDeleting(null) })
          }
        />
      )}
    </>
  )
}
